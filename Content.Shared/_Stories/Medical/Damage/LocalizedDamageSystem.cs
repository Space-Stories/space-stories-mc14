using Content.Shared._RMC14.Armor;
using Content.Shared._RMC14.Damage;
using Content.Shared._RMC14.Medical.Defibrillator;
using Content.Shared._RMC14.Weapons.Ranged;
using Content.Shared._Stories.Medical.BodyZones;
using Content.Shared._Stories.Medical.Shrapnel;
using Content.Shared._Stories.Medical.Surgery;
using Content.Shared._Stories.Medical.Targeting;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.FixedPoint;
using Content.Shared.Movement.Systems;
using Content.Shared.Rejuvenate;
using Content.Shared.Traits.Assorted;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Shared._Stories.Medical.Damage;

public sealed partial class LocalizedDamageSystem : EntitySystem
{
    [Dependency] private CMArmorSystem _armor = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private LocalizedBodySystem _localizedBody = default!;
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IRobustRandom _random = default!;

    private static readonly ProtoId<DamageGroupPrototype> BruteGroup = "Brute";
    private static readonly ProtoId<DamageGroupPrototype> BurnGroup = "Burn";
    private static readonly ProtoId<DamageTypePrototype> DefaultBruteType = "Blunt";
    private static readonly ProtoId<DamageTypePrototype> DefaultBurnType = "Heat";

    private readonly List<Entity<LimbDamageComponent>> _limbBuffer = new();
    private readonly List<Entity<LimbDamageComponent>> _damageableBuffer = new();
    private readonly List<Entity<LimbDamageComponent>> _neighborBuffer = new();
    private readonly HashSet<BodyZone> _visitedZones = new();
    private readonly HashSet<ProtoId<DamageTypePrototype>> _bruteTypes = new();
    private readonly HashSet<ProtoId<DamageTypePrototype>> _burnTypes = new();
    private readonly List<ProtoId<DamageTypePrototype>> _toRemove = new();

    public override void Initialize()
    {
        base.Initialize();

        CacheGroupTypes();

        SubscribeLocalEvent<LocalizedBodyComponent, RouteLocalizedDamageEvent>(OnRouteDamage);
        SubscribeLocalEvent<LocalizedBodyComponent, RejuvenateEvent>(OnRejuvenate);
    }

    private void CacheGroupTypes()
    {
        _bruteTypes.Clear();
        _burnTypes.Clear();

        if (_prototypes.TryIndex(BruteGroup, out var bruteProto))
        {
            foreach (var type in bruteProto.DamageTypes)
            {
                _bruteTypes.Add(type);
            }
        }

        if (_prototypes.TryIndex(BurnGroup, out var burnProto))
        {
            foreach (var type in burnProto.DamageTypes)
            {
                _burnTypes.Add(type);
            }
        }
    }

    private void OnRouteDamage(Entity<LocalizedBodyComponent> body, ref RouteLocalizedDamageEvent args)
    {
        if (args.Handled)
            return;

        if (_bruteTypes.Count == 0 || _burnTypes.Count == 0)
            CacheGroupTypes();

        if (!TryComp(body, out DamageableComponent? damageable))
            return;

        var bruteIn = FixedPoint2.Zero;
        var burnIn = FixedPoint2.Zero;
        var bruteSpec = new DamageSpecifier();
        var burnSpec = new DamageSpecifier();

        _toRemove.Clear();
        foreach (var (type, value) in args.Damage.DamageDict)
        {
            if (_bruteTypes.Contains(type))
            {
                bruteIn += value;
                bruteSpec.DamageDict[type] = value;
                _toRemove.Add(type);
            }
            else if (_burnTypes.Contains(type))
            {
                burnIn += value;
                burnSpec.DamageDict[type] = value;
                _toRemove.Add(type);
            }
        }

        if (_toRemove.Count == 0)
            return;

        foreach (var type in _toRemove)
        {
            args.Damage.DamageDict.Remove(type);
        }

        args.Handled = true;
        var appliedDelta = new DamageSpecifier();

        if (bruteIn < FixedPoint2.Zero || burnIn < FixedPoint2.Zero)
        {
            var healBrute = bruteIn < FixedPoint2.Zero ? -bruteIn : FixedPoint2.Zero;
            var healBurn = burnIn < FixedPoint2.Zero ? -burnIn : FixedPoint2.Zero;
            HealBody((body.Owner, body.Comp), damageable, healBrute, healBurn, args.Context, appliedDelta, args.Origin, args.Tool);
        }

        if (bruteIn > FixedPoint2.Zero || burnIn > FixedPoint2.Zero)
        {
            var posBrute = bruteIn > FixedPoint2.Zero ? bruteSpec : new DamageSpecifier();
            var posBurn = burnIn > FixedPoint2.Zero ? burnSpec : new DamageSpecifier();
            ApplyPositiveDamage((body.Owner, body.Comp), damageable, posBrute, posBurn, args, appliedDelta);
        }

        SyncMobDamage((body.Owner, body.Comp), damageable, appliedDelta, args.Origin, args.Tool);
        args.AppliedDelta = appliedDelta;
    }

    private void HealBody(
        Entity<LocalizedBodyComponent> body,
        DamageableComponent damageable,
        FixedPoint2 healBrute,
        FixedPoint2 healBurn,
        LocalizedDamageContext context,
        DamageSpecifier appliedDelta,
        EntityUid? origin,
        EntityUid? tool)
    {
        if (context.TargetZone is { } targetZone && _localizedBody.TryGetLimb((body.Owner, body.Comp), targetZone, out var targetLimb))
        {
            HealLimb(body.Owner, targetLimb, ref healBrute, ref healBurn, context, appliedDelta, origin, tool);
            return;
        }

        _localizedBody.GetLimbs((body.Owner, body.Comp), _limbBuffer);
        _damageableBuffer.Clear();
        foreach (var limb in _limbBuffer)
        {
            if (CanHealLimb(limb.Comp, healBrute > FixedPoint2.Zero, healBurn > FixedPoint2.Zero, context))
                _damageableBuffer.Add(limb);
        }

        while (_damageableBuffer.Count > 0 && (healBrute > FixedPoint2.Zero || healBurn > FixedPoint2.Zero))
        {
            var idx = _random.Next(_damageableBuffer.Count);
            var picked = _damageableBuffer[idx];
            _damageableBuffer.RemoveAt(idx);

            HealLimb(body.Owner, picked, ref healBrute, ref healBurn, context, appliedDelta, origin, tool);
        }
    }

    private static bool CanHealLimb(LimbDamageComponent limb, bool wantBrute, bool wantBurn, LocalizedDamageContext context)
    {
        if ((limb.Status & (LimbStatusFlags.Robot | LimbStatusFlags.Synthskin)) != 0 && !context.RoboRepair)
            return false;

        if (wantBrute && limb.Brute > FixedPoint2.Zero)
            return true;

        if (wantBurn && limb.Burn > FixedPoint2.Zero)
        {
            if ((limb.Status & (LimbStatusFlags.ThirdDegreeBurns | LimbStatusFlags.Eschar)) != 0 &&
                limb.Burn <= limb.BurnHealingThreshold)
            {
                return false;
            }

            return true;
        }

        return false;
    }

    private void HealLimb(
        EntityUid body,
        Entity<LimbDamageComponent> limb,
        ref FixedPoint2 brute,
        ref FixedPoint2 burn,
        LocalizedDamageContext context,
        DamageSpecifier appliedDelta,
        EntityUid? origin,
        EntityUid? tool)
    {
        var comp = limb.Comp;
        if ((comp.Status & (LimbStatusFlags.Robot | LimbStatusFlags.Synthskin)) != 0 && !context.RoboRepair)
            return;

        var bruteHealed = FixedPoint2.Zero;
        if (brute > FixedPoint2.Zero && comp.Brute > FixedPoint2.Zero)
        {
            bruteHealed = FixedPoint2.Min(brute, comp.Brute);
            comp.Brute -= bruteHealed;
            brute -= bruteHealed;
            appliedDelta.DamageDict[DefaultBruteType] = appliedDelta.DamageDict.GetValueOrDefault(DefaultBruteType) - bruteHealed;
        }

        var burnHealed = FixedPoint2.Zero;
        if (burn > FixedPoint2.Zero && comp.Burn > FixedPoint2.Zero)
        {
            var maxHeal = comp.Burn;
            if ((comp.Status & (LimbStatusFlags.ThirdDegreeBurns | LimbStatusFlags.Eschar)) != 0)
                maxHeal = FixedPoint2.Max(FixedPoint2.Zero, comp.Burn - comp.BurnHealingThreshold);

            burnHealed = FixedPoint2.Min(burn, maxHeal);
            if (burnHealed > FixedPoint2.Zero)
            {
                comp.Burn -= burnHealed;
                burn -= burnHealed;
                appliedDelta.DamageDict[DefaultBurnType] = appliedDelta.DamageDict.GetValueOrDefault(DefaultBurnType) - burnHealed;
            }
        }

        if (bruteHealed > FixedPoint2.Zero || burnHealed > FixedPoint2.Zero)
        {
            Dirty(limb);
            var ev = new LimbDamagedEvent(body, limb, -bruteHealed, -burnHealed, context, origin, tool);
            RaiseLocalEvent(body, ref ev);
        }
    }

    private void ApplyPositiveDamage(
        Entity<LocalizedBodyComponent> body,
        DamageableComponent damageable,
        DamageSpecifier bruteSpec,
        DamageSpecifier burnSpec,
        RouteLocalizedDamageEvent args,
        DamageSpecifier appliedDelta)
    {
        var context = args.Context;
        if (context.Distribution == DamageDistribution.SpreadAll)
        {
            _localizedBody.GetLimbs((body.Owner, body.Comp), _limbBuffer);
            _damageableBuffer.Clear();
            foreach (var limb in _limbBuffer)
            {
                if ((limb.Comp.Status & LimbStatusFlags.Destroyed) != 0)
                    continue;
                if (limb.Comp.Brute + limb.Comp.Burn >= limb.Comp.MaxDamage)
                    continue;
                if (_random.Prob(0.8f))
                    _damageableBuffer.Add(limb);
            }

            if (_damageableBuffer.Count == 0)
            {
                foreach (var limb in _limbBuffer)
                {
                    if ((limb.Comp.Status & LimbStatusFlags.Destroyed) == 0 &&
                        limb.Comp.Brute + limb.Comp.Burn < limb.Comp.MaxDamage)
                    {
                        _damageableBuffer.Add(limb);
                    }
                }
            }

            if (_damageableBuffer.Count == 0)
                return;

            var count = _damageableBuffer.Count;
            var splitBrute = bruteSpec.GetTotal() / count;
            var splitBurn = burnSpec.GetTotal() / count;

            foreach (var limb in _damageableBuffer)
            {
                var partSpec = new DamageSpecifier();
                if (splitBrute > FixedPoint2.Zero)
                {
                    foreach (var (t, v) in bruteSpec.DamageDict)
                    {
                        if (v > FixedPoint2.Zero)
                            partSpec.DamageDict[t] = v / count;
                    }
                }

                if (splitBurn > FixedPoint2.Zero)
                {
                    foreach (var (t, v) in burnSpec.DamageDict)
                    {
                        if (v > FixedPoint2.Zero)
                            partSpec.DamageDict[t] = v / count;
                    }
                }

                ApplyToZoneWithArmor(body, damageable, limb.Comp.Zone, partSpec, args, appliedDelta);
            }

            return;
        }

        BodyZone targetZone;
        if (context.Distribution == DamageDistribution.Single && context.TargetZone is { } z)
            targetZone = BodyZoneHelper.ToPhysicalZone(z);
        else if (args.Origin is { } origin && TryComp<StoriesTargetingComponent>(origin, out var targeting))
            targetZone = args.Tool is { } hitTool && HasComp<RMCBulletComponent>(hitTool)
                ? BodyZoneHelper.RollRandZone(_random, targeting.SelectedZone)
                : BodyZoneHelper.ToPhysicalZone(targeting.SelectedZone);
        else
            targetZone = BodyZoneHelper.PickRandomZone(_random);

        var combined = new DamageSpecifier();
        combined += bruteSpec;
        combined += burnSpec;
        ApplyToZoneWithArmor(body, damageable, targetZone, combined, args, appliedDelta);
    }

    private void ApplyToZoneWithArmor(
        Entity<LocalizedBodyComponent> body,
        DamageableComponent damageable,
        BodyZone zone,
        DamageSpecifier spec,
        RouteLocalizedDamageEvent args,
        DamageSpecifier appliedDelta)
    {
        if (spec.Empty)
            return;

        if (!args.IgnoreResistances)
        {
            if (damageable.DamageModifierSetId != null &&
                _prototypes.TryIndex<DamageModifierSetPrototype>(damageable.DamageModifierSetId, out var modifierSet))
            {
                spec = DamageSpecifier.ApplyModifierSet(spec, modifierSet);
            }

            spec = _armor.ModifyDamageForZone(body.Owner, zone, spec, args.Origin, args.Tool, args.ArmorPiercing);

            var evAfter = new DamageModifyAfterResistEvent(spec, args.Origin, args.Tool);
            RaiseLocalEvent(body.Owner, evAfter);
            spec = evAfter.Damage;
        }

        spec = _damageable.ApplyUniversalAllModifiers(spec);
        if (spec.Empty)
            return;

        var bruteAmt = FixedPoint2.Zero;
        var burnAmt = FixedPoint2.Zero;
        foreach (var (t, v) in spec.DamageDict)
        {
            if (v <= FixedPoint2.Zero)
                continue;

            if (_bruteTypes.Contains(t))
                bruteAmt += v;
            else if (_burnTypes.Contains(t))
                burnAmt += v;
        }

        if (bruteAmt <= FixedPoint2.Zero && burnAmt <= FixedPoint2.Zero)
            return;

        _visitedZones.Clear();
        ApplyLimbDamageRecursive(body, zone, bruteAmt, burnAmt, args.Context, args.Origin, args.Tool, args.IgnoreResistances, -1, -1, appliedDelta);
    }

    private void ApplyLimbDamageRecursive(
        Entity<LocalizedBodyComponent> body,
        BodyZone zone,
        FixedPoint2 brute,
        FixedPoint2 burn,
        LocalizedDamageContext context,
        EntityUid? origin,
        EntityUid? tool,
        bool ignoreResistances,
        int bruteReducedBy,
        int burnReducedBy,
        DamageSpecifier appliedDelta)
    {
        if (brute <= FixedPoint2.Zero && burn <= FixedPoint2.Zero)
            return;

        if (!_localizedBody.TryGetLimb((body.Owner, body.Comp), zone, out var limb))
            return;

        if ((limb.Comp.Status & LimbStatusFlags.Destroyed) != 0)
            return;

        _visitedZones.Add(zone);

        if (!ignoreResistances)
        {
            _armor.GetZoneArmor(body.Owner, zone, out var meleeArmor, out _, out var bioArmor, out _);
            var armorMod = TryComp<RMCArmorModifierComponent>(body.Owner, out var modComp) ? modComp : null;

            if (brute > FixedPoint2.Zero && bruteReducedBy >= 0 && meleeArmor > bruteReducedBy)
            {
                var diffSpec = new DamageSpecifier();
                diffSpec.DamageDict[DefaultBruteType] = brute;
                _armor.ApplyArmorResist(diffSpec, meleeArmor - bruteReducedBy, BruteGroup, armorMod?.MeleeArmorModifier ?? 5);
                brute = diffSpec.DamageDict[DefaultBruteType];
                bruteReducedBy = meleeArmor;
            }

            if (burn > FixedPoint2.Zero && burnReducedBy >= 0 && bioArmor > burnReducedBy)
            {
                var diffSpec = new DamageSpecifier();
                diffSpec.DamageDict[DefaultBurnType] = burn;
                _armor.ApplyArmorResist(diffSpec, bioArmor - burnReducedBy, BurnGroup, armorMod?.RangedArmorModifier ?? 4);
                burn = diffSpec.DamageDict[DefaultBurnType];
                burnReducedBy = bioArmor;
            }
        }

        var canInflict = FixedPoint2.Max(FixedPoint2.Zero, limb.Comp.MaxDamage - (limb.Comp.Brute + limb.Comp.Burn));
        var inflictBrute = FixedPoint2.Min(brute, canInflict);
        var remainBrute = brute - inflictBrute;
        canInflict = FixedPoint2.Max(FixedPoint2.Zero, canInflict - inflictBrute);

        var inflictBurn = FixedPoint2.Min(burn, canInflict);
        var remainBurn = burn - inflictBurn;

        if (inflictBrute > FixedPoint2.Zero || inflictBurn > FixedPoint2.Zero)
        {
            limb.Comp.Brute += inflictBrute;
            limb.Comp.Burn += inflictBurn;
            Dirty(limb);

            if (inflictBrute > FixedPoint2.Zero)
                appliedDelta.DamageDict[DefaultBruteType] = appliedDelta.DamageDict.GetValueOrDefault(DefaultBruteType) + inflictBrute;
            if (inflictBurn > FixedPoint2.Zero)
                appliedDelta.DamageDict[DefaultBurnType] = appliedDelta.DamageDict.GetValueOrDefault(DefaultBurnType) + inflictBurn;

            var ev = new LimbDamagedEvent(body.Owner, limb, inflictBrute, inflictBurn, context, origin, tool, brute);
            RaiseLocalEvent(body.Owner, ref ev);
        }
        else if (brute > FixedPoint2.Zero && !context.NoLimbLoss)
        {
            var ev = new LimbDamagedEvent(body.Owner, limb, FixedPoint2.Zero, FixedPoint2.Zero, context, origin, tool, brute);
            RaiseLocalEvent(body.Owner, ref ev);
        }

        if (remainBrute > FixedPoint2.Zero || remainBurn > FixedPoint2.Zero)
        {
            _neighborBuffer.Clear();
            if (limb.Comp.ParentZone is { } parent && !_visitedZones.Contains(parent) &&
                _localizedBody.TryGetLimb((body.Owner, body.Comp), parent, out var parentLimb))
            {
                _neighborBuffer.Add(parentLimb);
            }

            foreach (var childZone in limb.Comp.ChildZones)
            {
                if (!_visitedZones.Contains(childZone) &&
                    _localizedBody.TryGetLimb((body.Owner, body.Comp), childZone, out var childLimb))
                {
                    _neighborBuffer.Add(childLimb);
                }
            }

            if (_neighborBuffer.Count > 0)
            {
                var next = _neighborBuffer[_random.Next(_neighborBuffer.Count)];
                if (!ignoreResistances && (bruteReducedBy < 0 || burnReducedBy < 0))
                {
                    _armor.GetZoneArmor(body.Owner, zone, out var curMelee, out _, out var curBio, out _);
                    if (bruteReducedBy < 0)
                        bruteReducedBy = curMelee;
                    if (burnReducedBy < 0)
                        burnReducedBy = curBio;
                }

                ApplyLimbDamageRecursive(body, next.Comp.Zone, remainBrute, remainBurn, context with { NoLimbLoss = true }, origin, tool, ignoreResistances, bruteReducedBy, burnReducedBy, appliedDelta);
            }
        }
    }

    public void ApplyLimbDamage(EntityUid body, Entity<LimbDamageComponent> limb, FixedPoint2 brute, FixedPoint2 burn)
    {
        if (!TryComp<LocalizedBodyComponent>(body, out var bodyComp) ||
            !TryComp<DamageableComponent>(body, out var damageable))
        {
            return;
        }

        if (brute <= FixedPoint2.Zero && burn <= FixedPoint2.Zero)
            return;

        limb.Comp.Brute += brute;
        limb.Comp.Burn += burn;
        Dirty(limb);

        var ev = new LimbDamagedEvent(body, limb, brute, burn, default, null, null);
        RaiseLocalEvent(body, ref ev);

        SyncMobDamage((body, bodyComp), damageable);
    }

    public void SyncMobDamage(
        Entity<LocalizedBodyComponent> body,
        DamageableComponent damageable,
        DamageSpecifier? delta = null,
        EntityUid? origin = null,
        EntityUid? tool = null)
    {
        var totalBrute = FixedPoint2.Zero;
        var totalBurn = FixedPoint2.Zero;

        _localizedBody.GetLimbs((body.Owner, body.Comp), _limbBuffer);
        foreach (var limb in _limbBuffer)
        {
            totalBrute += limb.Comp.Brute;
            totalBurn += limb.Comp.Burn;
        }

        var dict = damageable.Damage.DamageDict;
        foreach (var type in _bruteTypes)
        {
            if (dict.ContainsKey(type))
                dict[type] = FixedPoint2.Zero;
        }
        foreach (var type in _burnTypes)
        {
            if (dict.ContainsKey(type))
                dict[type] = FixedPoint2.Zero;
        }

        dict[DefaultBruteType] = totalBrute;
        dict[DefaultBurnType] = totalBurn;

        _damageable.DamageChanged(body.Owner, damageable, delta, origin: origin, tool: tool);
    }

    private void OnRejuvenate(Entity<LocalizedBodyComponent> body, ref RejuvenateEvent args)
    {
        _localizedBody.GetLimbs((body.Owner, body.Comp), _limbBuffer);
        foreach (var limb in _limbBuffer)
        {
            limb.Comp.Brute = FixedPoint2.Zero;
            limb.Comp.Burn = FixedPoint2.Zero;
            if ((limb.Comp.Status & LimbStatusFlags.Synthskin) != 0)
                limb.Comp.Status = LimbStatusFlags.Synthskin;
            else if ((limb.Comp.Status & LimbStatusFlags.Robot) != 0)
                limb.Comp.Status = LimbStatusFlags.Robot;
            else
                limb.Comp.Status = LimbStatusFlags.Organic;

            Dirty(limb);

            RemComp<LimbSurgeryStateComponent>(limb.Owner);
            if (TryComp<EmbeddedObjectsComponent>(limb.Owner, out var emb))
            {
                for (var i = emb.Items.Count - 1; i >= 0; i--)
                {
                    QueueDel(emb.Items[i]);
                }
                RemComp<EmbeddedObjectsComponent>(limb.Owner);
            }
        }

        RemComp<RMCDefibrillatorBlockedComponent>(body.Owner);
        RemComp<UnrevivableComponent>(body.Owner);
        _movementSpeed.RefreshMovementSpeedModifiers(body.Owner);

        if (TryComp(body, out DamageableComponent? damageable))
            SyncMobDamage(body, damageable);
    }
}
