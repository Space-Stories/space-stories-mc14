using Content.Shared._RMC14.Armor;
using Content.Shared._RMC14.Marines.Skills;
using Content.Shared._Stories.Medical.Bleeding;
using Content.Shared._Stories.Medical.BodyZones;
using Content.Shared._Stories.Medical.Damage;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs.Systems;
using Content.Shared.Rejuvenate;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Shared._Stories.Medical.Wounds;

public sealed partial class LimbWoundsSystem : EntitySystem
{
    private static readonly EntProtoId<SkillDefinitionComponent> EnduranceSkill = "RMCSkillEndurance";

    [Dependency] private CMArmorSystem _armor = default!;
    [Dependency] private BleedingSystem _bleeding = default!;
    [Dependency] private LocalizedBodySystem _localizedBody = default!;
    [Dependency] private LocalizedDamageSystem _localizedDamage = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SkillsSystem _skills = default!;
    [Dependency] private IGameTiming _timing = default!;

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(2);
    private static readonly FixedPoint2 UntreatedHealRate = FixedPoint2.New(0.105f);
    private static readonly FixedPoint2 TreatedHealRate = FixedPoint2.New(0.375f);
    private static readonly FixedPoint2 BleedThreshold = FixedPoint2.New(10);
    private static readonly FixedPoint2 SutureIncrement = FixedPoint2.New(10);

    private readonly List<Entity<LimbDamageComponent>> _limbBuffer = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<LocalizedBodyComponent, LimbDamagedEvent>(OnLimbDamaged);
        SubscribeLocalEvent<ActiveLimbWoundsComponent, RejuvenateEvent>(OnRejuvenate);
    }

    private void OnRejuvenate(Entity<ActiveLimbWoundsComponent> ent, ref RejuvenateEvent args)
    {
        _localizedBody.GetLimbs(ent.Owner, _limbBuffer);
        foreach (var limb in _limbBuffer)
        {
            if (TryComp(limb, out LimbWoundsComponent? wounds))
            {
                wounds.Wounds.Clear();
                Dirty(limb, wounds);
            }

            if (TryComp(limb, out LimbSuturesComponent? sutures))
            {
                sutures.SuturedBrute = FixedPoint2.Zero;
                sutures.SuturedBurn = FixedPoint2.Zero;
                Dirty(limb, sutures);
            }
        }

        RemCompDeferred<ActiveLimbWoundsComponent>(ent);
    }

    private void OnLimbDamaged(Entity<LocalizedBodyComponent> body, ref LimbDamagedEvent args)
    {
        if (args.BruteDelta > FixedPoint2.Zero)
        {
            var isRobot = (args.Limb.Comp.Status & (LimbStatusFlags.Robot | LimbStatusFlags.Synthskin)) != 0;
            var isCut = !isRobot && (args.Context.Sharp || _random.Prob(Math.Clamp(args.BruteDelta.Float() * 0.02f, 0f, 1f)));
            var kind = isCut ? WoundKind.Cut : WoundKind.Bruise;

            var widened = AddWound(args.Limb, kind, args.BruteDelta);

            if (args.BruteDelta >= BleedThreshold || widened)
                _bleeding.AddExternalBleeding(body.Owner, args.Limb, args.BruteDelta.Float());

            if (_net.IsServer && !isRobot && args.BruteDelta > BleedThreshold)
            {
                _armor.GetZoneArmor(body.Owner, args.Limb.Comp.Zone, out _, out _, out _, out var internalDmg);
                var endurance = _skills.GetSkill(body.Owner, EnduranceSkill);
                var reduced = MedicalArmorHelper.CalculateInternalDamageReduction(
                    2f * args.BruteDelta.Float() / 3f,
                    internalDmg + endurance * 5f,
                    0f,
                    args.Limb.Comp.Brute.Float(),
                    args.Limb.Comp.MaxDamage.Float());
                if (_random.Prob(Math.Clamp(reduced / 100f, 0f, 1f)))
                    _bleeding.AddInternalBleeding(body.Owner, args.Limb, 40f);
            }

            EnsureActiveMarker(body.Owner);
        }
        else if (args.BruteDelta < FixedPoint2.Zero)
        {
            ReduceWounds(args.Limb, WoundType.Brute, -args.BruteDelta);
            if (args.Limb.Comp.Brute <= FixedPoint2.Zero && TryComp(args.Limb, out LimbSuturesComponent? bSutures) && bSutures.SuturedBrute > FixedPoint2.Zero)
            {
                bSutures.SuturedBrute = FixedPoint2.Zero;
                Dirty(args.Limb, bSutures);
            }
        }

        if (args.BurnDelta > FixedPoint2.Zero)
        {
            AddWound(args.Limb, WoundKind.Burn, args.BurnDelta);
            EnsureActiveMarker(body.Owner);
        }
        else if (args.BurnDelta < FixedPoint2.Zero)
        {
            ReduceWounds(args.Limb, WoundType.Burn, -args.BurnDelta);
            if (args.Limb.Comp.Burn <= FixedPoint2.Zero && TryComp(args.Limb, out LimbSuturesComponent? hSutures) && hSutures.SuturedBurn > FixedPoint2.Zero)
            {
                hSutures.SuturedBurn = FixedPoint2.Zero;
                Dirty(args.Limb, hSutures);
            }
        }
    }

    private bool AddWound(Entity<LimbDamageComponent> limb, WoundKind kind, FixedPoint2 damage)
    {
        var comp = EnsureComp<LimbWoundsComponent>(limb);

        if (comp.Wounds.Count > 0 && damage >= 5 && (kind == WoundKind.Cut || kind == WoundKind.Bruise))
        {
            var widenProb = Math.Min(0.5f + (comp.Wounds.Count - 1) * 0.1f, 0.9f);
            if (_random.Prob(widenProb))
            {
                for (var i = 0; i < comp.Wounds.Count; i++)
                {
                    var w = comp.Wounds[i];
                    if (w.Kind == kind && w.Amount == 1)
                    {
                        w.Damage += damage;
                        w.Treated = false;
                        comp.Wounds[i] = w;
                        Dirty(limb, comp);
                        return true;
                    }
                }
            }
        }

        var entry = new LimbWoundEntry(kind, damage, 1, false, _timing.CurTime);
        var stage = WoundHelper.GetWoundStage(kind, damage);

        for (var i = 0; i < comp.Wounds.Count; i++)
        {
            var other = comp.Wounds[i];
            if (other.Kind == entry.Kind &&
                other.Treated == entry.Treated &&
                WoundHelper.GetWoundStage(other.Kind, other.Damage / Math.Max(1, other.Amount)) == stage)
            {
                other.Damage += entry.Damage;
                other.Amount += entry.Amount;
                other.CreatedAt = entry.CreatedAt;
                comp.Wounds[i] = other;
                Dirty(limb, comp);
                return false;
            }
        }

        comp.Wounds.Add(entry);
        Dirty(limb, comp);
        return false;
    }

    private void ReduceWounds(Entity<LimbDamageComponent> limb, WoundType type, FixedPoint2 amount)
    {
        if (!TryComp(limb, out LimbWoundsComponent? comp) || comp.Wounds.Count == 0)
            return;

        var remaining = amount;
        for (var i = comp.Wounds.Count - 1; i >= 0 && remaining > FixedPoint2.Zero; i--)
        {
            var w = comp.Wounds[i];
            var matches = type == WoundType.Brute
                ? w.Kind is WoundKind.Cut or WoundKind.Bruise
                : w.Kind == WoundKind.Burn;

            if (!matches)
                continue;

            var heal = FixedPoint2.Min(w.Damage, remaining);
            w.Damage -= heal;
            remaining -= heal;

            if (w.Damage <= FixedPoint2.Zero)
                comp.Wounds.RemoveAt(i);
            else
                comp.Wounds[i] = w;
        }

        Dirty(limb, comp);
    }

    public bool HasUntreated(EntityUid body, WoundType type)
    {
        _localizedBody.GetLimbs(body, _limbBuffer);
        foreach (var limb in _limbBuffer)
        {
            if (HasUntreatedOnLimb(limb, type))
                return true;
        }

        return false;
    }

    public bool HasUntreatedOnLimb(EntityUid limbUid, WoundType type)
    {
        if (!TryComp(limbUid, out LimbWoundsComponent? comp))
            return false;

        foreach (var w in comp.Wounds)
        {
            if (w.Treated)
                continue;

            if (type == WoundType.Brute && (w.Kind == WoundKind.Cut || w.Kind == WoundKind.Bruise))
                return true;
            if (type == WoundType.Burn && w.Kind == WoundKind.Burn)
                return true;
        }

        return false;
    }

    public bool BandageLimb(Entity<LimbDamageComponent> limb)
    {
        _bleeding.StopExternalBleeding(limb);

        if (!TryComp(limb, out LimbWoundsComponent? comp))
            return false;

        var changed = false;
        for (var i = 0; i < comp.Wounds.Count; i++)
        {
            var w = comp.Wounds[i];
            if ((w.Kind == WoundKind.Cut || w.Kind == WoundKind.Bruise) && !w.Treated)
            {
                w.Treated = true;
                comp.Wounds[i] = w;
                changed = true;
            }
        }

        if (changed)
            Dirty(limb, comp);

        return changed;
    }

    public bool SalveLimb(Entity<LimbDamageComponent> limb, bool clearThirdDegreeBurns)
    {
        var changed = false;
        if (clearThirdDegreeBurns && (limb.Comp.Status & LimbStatusFlags.ThirdDegreeBurns) != 0)
        {
            limb.Comp.Status &= ~LimbStatusFlags.ThirdDegreeBurns;
            Dirty(limb);
            changed = true;
        }

        if (TryComp(limb, out LimbWoundsComponent? comp))
        {
            for (var i = 0; i < comp.Wounds.Count; i++)
            {
                var w = comp.Wounds[i];
                if (w.Kind == WoundKind.Burn && !w.Treated)
                {
                    w.Treated = true;
                    comp.Wounds[i] = w;
                    changed = true;
                }
            }

            if (changed)
                Dirty(limb, comp);
        }

        return changed;
    }

    public FixedPoint2 GetAvailableSutureAmount(Entity<LimbDamageComponent> limb, WoundType type)
    {
        var sutures = EnsureComp<LimbSuturesComponent>(limb);
        if (type == WoundType.Brute)
        {
            var totalOriginal = limb.Comp.Brute + sutures.SuturedBrute;
            var cap = totalOriginal * 0.5f;
            var remainingCap = FixedPoint2.Max(FixedPoint2.Zero, cap - sutures.SuturedBrute);
            return FixedPoint2.Min(SutureIncrement, FixedPoint2.Min(limb.Comp.Brute, remainingCap));
        }

        if (type == WoundType.Burn)
        {
            var totalOriginal = limb.Comp.Burn + sutures.SuturedBurn;
            var cap = totalOriginal * 0.5f;
            var remainingCap = FixedPoint2.Max(FixedPoint2.Zero, cap - sutures.SuturedBurn);
            return FixedPoint2.Min(SutureIncrement, FixedPoint2.Min(limb.Comp.Burn, remainingCap));
        }

        return FixedPoint2.Zero;
    }

    public bool ApplySutures(EntityUid body, Entity<LimbDamageComponent> limb, WoundType type)
    {
        var amount = GetAvailableSutureAmount(limb, type);
        if (amount <= FixedPoint2.Zero)
            return false;

        var sutures = EnsureComp<LimbSuturesComponent>(limb);
        if (type == WoundType.Brute)
        {
            sutures.SuturedBrute += amount;
            limb.Comp.Brute = FixedPoint2.Max(FixedPoint2.Zero, limb.Comp.Brute - amount);
            ReduceWounds(limb, WoundType.Brute, amount);
            BandageLimb(limb);
        }
        else if (type == WoundType.Burn)
        {
            sutures.SuturedBurn += amount;
            limb.Comp.Burn = FixedPoint2.Max(FixedPoint2.Zero, limb.Comp.Burn - amount);
            ReduceWounds(limb, WoundType.Burn, amount);
            SalveLimb(limb, true);
        }

        Dirty(limb, sutures);
        Dirty(limb);

        if (TryComp(body, out DamageableComponent? damageable) && TryComp(body, out LocalizedBodyComponent? locBody))
            _localizedDamage.SyncMobDamage((body, locBody), damageable);

        return true;
    }

    public void AddKitSutures(Entity<LimbDamageComponent> limb, WoundType type, FixedPoint2 amount)
    {
        if (amount <= FixedPoint2.Zero || !TryComp(limb, out LimbSuturesComponent? sutures))
            return;

        if (type == WoundType.Brute)
            sutures.SuturedBrute += amount;
        else if (type == WoundType.Burn)
            sutures.SuturedBurn += amount;

        Dirty(limb, sutures);
    }

    private void EnsureActiveMarker(EntityUid body)
    {
        if (!HasComp<ActiveLimbWoundsComponent>(body))
        {
            var active = AddComp<ActiveLimbWoundsComponent>(body);
            active.NextUpdate = _timing.CurTime + UpdateInterval;
            Dirty(body, active);
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!_net.IsServer)
            return;

        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<ActiveLimbWoundsComponent>();
        while (query.MoveNext(out var uid, out var active))
        {
            if (curTime < active.NextUpdate)
                continue;

            active.NextUpdate = curTime + UpdateInterval;

            if (_mobState.IsDead(uid))
                continue;

            var anyWounds = false;
            var changed = false;

            _localizedBody.GetLimbs(uid, _limbBuffer);
            foreach (var limb in _limbBuffer)
            {
                if (!TryComp(limb, out LimbWoundsComponent? comp) || comp.Wounds.Count == 0)
                    continue;

                if ((limb.Comp.Status & (LimbStatusFlags.Robot | LimbStatusFlags.Synthskin)) != 0)
                    continue;

                anyWounds = true;
                var woundCount = comp.Wounds.Count;
                var isAlive = _mobState.IsAlive(uid);

                for (var i = comp.Wounds.Count - 1; i >= 0; i--)
                {
                    var w = comp.Wounds[i];
                    if (w.Kind == WoundKind.InternalBleeding)
                        continue;

                    var healAmt = FixedPoint2.Zero;
                    if (w.Treated)
                        healAmt = TreatedHealRate / (woundCount + 1);
                    else if (isAlive && w.Damage / Math.Max(1, w.Amount) <= WoundHelper.GetAutohealCutoff(w.Kind))
                        healAmt = UntreatedHealRate / (woundCount + 1);

                    if (healAmt <= FixedPoint2.Zero)
                        continue;

                    if (w.Kind == WoundKind.Burn &&
                        (limb.Comp.Status & (LimbStatusFlags.ThirdDegreeBurns | LimbStatusFlags.Eschar)) != 0)
                    {
                        var maxBurnHeal = FixedPoint2.Max(FixedPoint2.Zero, limb.Comp.Burn - limb.Comp.BurnHealingThreshold);
                        healAmt = FixedPoint2.Min(healAmt, maxBurnHeal);
                        if (healAmt <= FixedPoint2.Zero)
                            continue;
                    }

                    var actualHeal = FixedPoint2.Min(w.Damage, healAmt);
                    w.Damage -= actualHeal;

                    if (w.Kind == WoundKind.Cut || w.Kind == WoundKind.Bruise)
                        limb.Comp.Brute = FixedPoint2.Max(FixedPoint2.Zero, limb.Comp.Brute - actualHeal);
                    else if (w.Kind == WoundKind.Burn)
                        limb.Comp.Burn = FixedPoint2.Max(FixedPoint2.Zero, limb.Comp.Burn - actualHeal);

                    changed = true;
                    if (w.Damage <= FixedPoint2.Zero)
                        comp.Wounds.RemoveAt(i);
                    else
                        comp.Wounds[i] = w;
                }

                if (TryComp(limb, out LimbSuturesComponent? limbSutures))
                {
                    var sutureDirty = false;
                    if (limb.Comp.Brute <= FixedPoint2.Zero && limbSutures.SuturedBrute > FixedPoint2.Zero)
                    {
                        limbSutures.SuturedBrute = FixedPoint2.Zero;
                        sutureDirty = true;
                    }
                    if (limb.Comp.Burn <= FixedPoint2.Zero && limbSutures.SuturedBurn > FixedPoint2.Zero)
                    {
                        limbSutures.SuturedBurn = FixedPoint2.Zero;
                        sutureDirty = true;
                    }
                    if (sutureDirty)
                        Dirty(limb, limbSutures);
                }

                Dirty(limb, comp);
                Dirty(limb);
            }

            if (changed && TryComp(uid, out DamageableComponent? damageable) && TryComp(uid, out LocalizedBodyComponent? locBody))
                _localizedDamage.SyncMobDamage((uid, locBody), damageable);

            if (!anyWounds)
                RemCompDeferred<ActiveLimbWoundsComponent>(uid);
            else
                Dirty(uid, active);
        }
    }
}
