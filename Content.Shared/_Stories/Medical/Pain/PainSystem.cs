using Content.Shared._RMC14.Damage;
using Content.Shared._RMC14.Medical.Stasis;
using Content.Shared._RMC14.Medical.Surgery;
using Content.Shared._RMC14.Xenonids;
using Content.Shared._Stories.Medical.Bleeding;
using Content.Shared._Stories.Medical.BodyZones;
using Content.Shared._Stories.Medical.Organs;
using Content.Shared._Stories.Medical.Surgery;
using Content.Shared.Alert;
using Content.Shared.Body.Systems;
using Content.Shared.Buckle.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Pulling.Events;
using Content.Shared.Movement.Systems;
using Content.Shared.Rejuvenate;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared._Stories.Medical.Pain;

public sealed partial class PainSystem : EntitySystem
{
    private static readonly ProtoId<DamageTypePrototype> AsphyxiationType = "Asphyxiation";
    private static readonly ProtoId<AlertPrototype> PainAlert = "STPain";
    private static readonly ProtoId<AlertPrototype> PainNumbAlert = "STPainNumb";
    private static readonly ProtoId<AlertPrototype> PainDeadAlert = "STPainDead";
    private static readonly TimeSpan ProcessInterval = TimeSpan.FromSeconds(2);

    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private SharedBodySystem _body = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private LocalizedBodySystem _localizedBody = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private IGameTiming _timing = default!;

    private readonly List<Entity<LimbDamageComponent>> _limbBuffer = new();
    private TimeSpan _nextProcessTime;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PainComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<PainComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<PainComponent, RejuvenateEvent>(OnRejuvenate);
        SubscribeLocalEvent<PainComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshMovementSpeed);
        SubscribeLocalEvent<PainComponent, DamageStateCritBeforeDamageEvent>(OnCritBeforeDamage);
        SubscribeLocalEvent<PainComponent, PullStartedMessage>(OnPullStarted);
        SubscribeLocalEvent<PainComponent, ThrownEvent>(OnThrown);
    }

    private void OnStartup(Entity<PainComponent> ent, ref ComponentStartup args)
    {
        UpdatePainAlert(ent, ent.Comp);
    }

    private void OnMobStateChanged(Entity<PainComponent> ent, ref MobStateChangedEvent args)
    {
        UpdatePainAlert(ent, ent.Comp);
    }

    private void OnRejuvenate(Entity<PainComponent> ent, ref RejuvenateEvent args)
    {
        ent.Comp.Pain = 0f;
        ent.Comp.PainReduction = 0f;
        ent.Comp.Level = PainLevel.None;
        ent.Comp.InPainCrit = false;
        Dirty(ent);

        _movementSpeed.RefreshMovementSpeedModifiers(ent);
        UpdatePainAlert(ent, ent.Comp);
    }

    private void OnRefreshMovementSpeed(Entity<PainComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (!ent.Comp.FeelsPain)
            return;

        var mult = ent.Comp.Level switch
        {
            PainLevel.Low => 0.95f,
            PainLevel.Moderate => 0.90f,
            PainLevel.High => 0.80f,
            PainLevel.Severe => 0.65f,
            PainLevel.Horrible => 0.50f,
            _ => 1f,
        };

        if (mult < 1f)
            args.ModifySpeed(mult, mult);
    }

    private void OnCritBeforeDamage(Entity<PainComponent> ent, ref DamageStateCritBeforeDamageEvent args)
    {
        if (TryComp<MedicalStatusComponent>(ent, out var status) &&
            status.HasChemEffect(ChemEffectFlags.Inaprovaline | ChemEffectFlags.Cardiostabilizing))
        {
            args.Damage = new DamageSpecifier();
        }
    }

    private void OnPullStarted(Entity<PainComponent> ent, ref PullStartedMessage args)
    {
        if (!_net.IsServer || !ent.Comp.FeelsPain)
            return;

        if (args.PulledUid != ent.Owner || !HasComp<XenoComponent>(args.PullerUid))
            return;

        if (!_mobState.IsCritical(ent))
            return;

        var spec = new DamageSpecifier();
        spec.DamageDict[AsphyxiationType] = FixedPoint2.New(20);
        _damageable.TryChangeDamage(ent, spec, ignoreResistances: true, interruptsDoAfters: false);
    }

    private void OnThrown(Entity<PainComponent> ent, ref ThrownEvent args)
    {
        if (!_net.IsServer || !ent.Comp.FeelsPain)
            return;

        if (args.User is not { } user || !HasComp<XenoComponent>(user))
            return;

        if (!_mobState.IsCritical(ent))
            return;

        var spec = new DamageSpecifier();
        spec.DamageDict[AsphyxiationType] = FixedPoint2.New(200);
        _damageable.TryChangeDamage(ent, spec, ignoreResistances: true, interruptsDoAfters: false);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!_net.IsServer)
            return;

        var curTime = _timing.CurTime;
        if (curTime < _nextProcessTime)
            return;

        _nextProcessTime = curTime + ProcessInterval;

        var query = EntityQueryEnumerator<PainComponent>();
        while (query.MoveNext(out var mob, out var pain))
        {
            if (!pain.FeelsPain || _mobState.IsDead(mob) || HasComp<CMInStasisComponent>(mob))
                continue;

            var rawPain = ComputeRawPain(mob);
            var hasStatus = TryComp<MedicalStatusComponent>(mob, out var status);
            var reduction = 0f;

            if (TryComp<BuckleComponent>(mob, out var buckle) &&
                buckle.Buckled &&
                buckle.BuckledTo is { } strap &&
                HasComp<CMOperatingTableComponent>(strap))
            {
                reduction = 200f;
            }
            else if (hasStatus && status != null)
            {
                var receptorFactor = 1f - Math.Clamp(status.OpiateReceptorDeficiency, 0f, 0.8f);
                if (status.HasChemEffect(ChemEffectFlags.NoPain))
                    reduction = 200f;
                else if (status.HasChemEffect(ChemEffectFlags.Oxycodone))
                    reduction = 120f * receptorFactor;
                else if (status.HasChemEffect(ChemEffectFlags.Tramadol))
                    reduction = 100f * receptorFactor;
                else if (status.HasChemEffect(ChemEffectFlags.Paracetamol))
                    reduction = 40f * receptorFactor;
            }

            var newReduction = Math.Max(0f, reduction - 0.25f * rawPain);
            var newPain = Math.Clamp(rawPain - newReduction, 0f, 200f);

            var newLevel = newPain switch
            {
                >= 160f => PainLevel.Horrible,
                >= 140f => PainLevel.Severe,
                >= 120f => PainLevel.High,
                >= 80f => PainLevel.Moderate,
                >= 40f => PainLevel.Low,
                _ => PainLevel.None,
            };

            var inPainCrit = newPain >= pain.PainCritThreshold &&
                             (!hasStatus || status == null || !status.HasChemEffect(ChemEffectFlags.StunImmune));

            if (inPainCrit && (newPain >= 160f || !pain.InPainCrit))
                _stun.TryParalyze(mob, TimeSpan.FromSeconds(newPain >= 160f ? 3.5 : 3), refresh: true);

            var levelChanged = newLevel != pain.Level;
            var painCritChanged = inPainCrit != pain.InPainCrit;

            if (levelChanged ||
                painCritChanged ||
                Math.Abs(newPain - pain.Pain) > 0.01f ||
                Math.Abs(newReduction - pain.PainReduction) > 0.01f)
            {
                pain.PainReduction = newReduction;
                pain.Pain = newPain;
                pain.Level = newLevel;
                pain.InPainCrit = inPainCrit;
                Dirty(mob, pain);
            }

            if (levelChanged)
                _movementSpeed.RefreshMovementSpeedModifiers(mob);

            UpdatePainAlert(mob, pain);

            if (newLevel >= PainLevel.Severe &&
                (!hasStatus || status == null || !status.HasChemEffect(ChemEffectFlags.Inaprovaline)))
            {
                var oxy = newLevel == PainLevel.Horrible ? 0.5f : 0.1f;
                var spec = new DamageSpecifier();
                spec.DamageDict[AsphyxiationType] = FixedPoint2.New(oxy);
                _damageable.TryChangeDamage(mob, spec, ignoreResistances: true, interruptsDoAfters: false);
            }
        }
    }

    public void UpdatePainAlert(EntityUid mob, PainComponent pain)
    {
        if (!pain.FeelsPain)
            return;

        if (_mobState.IsDead(mob))
        {
            _alerts.ShowAlert(mob, PainDeadAlert);
            return;
        }

        if (TryComp<MedicalStatusComponent>(mob, out var status) &&
            status.HasChemEffect(ChemEffectFlags.NoPain))
        {
            _alerts.ShowAlert(mob, PainNumbAlert);
            return;
        }

        var severity = pain.InPainCrit || _mobState.IsCritical(mob)
            ? (short) 6
            : (short) pain.Level;

        _alerts.ShowAlert(mob, PainAlert, severity);
    }

    private float ComputeRawPain(EntityUid mob)
    {
        var total = 0f;

        _limbBuffer.Clear();
        _localizedBody.GetLimbs(mob, _limbBuffer);
        foreach (var limb in _limbBuffer)
        {
            var l = limb.Comp;
            if (l.Status.HasFlag(LimbStatusFlags.Robot))
                continue;

            if (l.Status.HasFlag(LimbStatusFlags.Destroyed) && !l.Status.HasFlag(LimbStatusFlags.Amputated))
            {
                total += 40f;
                continue;
            }

            total += l.Brute.Float() + l.Burn.Float() * 1.2f;

            if (l.Status.HasFlag(LimbStatusFlags.Broken))
                total += l.Status.HasFlag(LimbStatusFlags.Splinted) ? 10f : 25f;

            if (l.Status.HasFlag(LimbStatusFlags.Eschar))
                total += 10f;

            if (TryComp<LimbSurgeryStateComponent>(limb, out var surg) && surg.IncisionOpen)
                total += surg.SkinRetracted || surg.BoneSawed ? 35f : 20f;
        }

        if (TryComp<DamageableComponent>(mob, out var damageable) &&
            damageable.DamagePerGroup.TryGetValue("Toxin", out var toxin))
        {
            total += toxin.Float() * 1.5f;
        }

        foreach (var (organId, _) in _body.GetBodyOrgans(mob))
        {
            if (!TryComp<OrganDamageComponent>(organId, out var organ) || organ.Robot)
                continue;

            total += organ.Damage * 2f;
        }

        return total;
    }
}
