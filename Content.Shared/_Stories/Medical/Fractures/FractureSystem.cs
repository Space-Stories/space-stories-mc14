using Content.Shared._RMC14.Armor;
using Content.Shared._RMC14.Marines.Skills;
using Content.Shared._Stories.Medical.Bleeding;
using Content.Shared._Stories.Medical.BodyZones;
using Content.Shared._Stories.Medical.Damage;
using Content.Shared._Stories.Medical.Dismemberment;
using Content.Shared._Stories.Medical.Organs;
using Content.Shared._Stories.Medical.Targeting;
using Content.Shared.Body.Systems;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Rejuvenate;
using Content.Shared.Stacks;
using Content.Shared.Standing;
using Content.Shared.Stunnable;
using Content.Shared.Verbs;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Shared._Stories.Medical.Fractures;

public sealed partial class FractureSystem : EntitySystem
{
    private static readonly EntProtoId<SkillDefinitionComponent> EnduranceSkill = "RMCSkillEndurance";
    private static readonly EntProtoId<SkillDefinitionComponent> MedicalSkill = "RMCSkillMedical";

    [Dependency] private CMArmorSystem _armor = default!;
    [Dependency] private BleedingSystem _bleeding = default!;
    [Dependency] private SharedBodySystem _body = default!;
    [Dependency] private DismembermentSystem _dismemberment = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private LocalizedBodySystem _localizedBody = default!;
    [Dependency] private LocalizedDamageSystem _localizedDamage = default!;
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private OrganDamageSystem _organs = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SkillsSystem _skills = default!;
    [Dependency] private SharedStackSystem _stacks = default!;
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private IGameTiming _timing = default!;

    private readonly List<Entity<LimbDamageComponent>> _limbBuffer = new();
    private readonly List<Entity<OrganDamageComponent>> _organBuffer = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MedicalStatusComponent, LimbDamagedEvent>(OnLimbDamaged);
        SubscribeLocalEvent<SplintComponent, UseInHandEvent>(OnSplintUseInHand);
        SubscribeLocalEvent<SplintComponent, AfterInteractEvent>(OnSplintAfterInteract);
        SubscribeLocalEvent<SplintComponent, ApplySplintDoAfterEvent>(OnSplintDoAfter);
        SubscribeLocalEvent<MedicalStatusComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
        SubscribeLocalEvent<ActiveFractureComponent, MoveEvent>(OnFractureMove);
        SubscribeLocalEvent<ActiveFractureComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshMovementSpeed);
        SubscribeLocalEvent<ActiveFractureComponent, RejuvenateEvent>(OnRejuvenate);
    }

    private void OnRejuvenate(Entity<ActiveFractureComponent> ent, ref RejuvenateEvent args)
    {
        RemComp<ActiveFractureComponent>(ent);
        _movementSpeed.RefreshMovementSpeedModifiers(ent);
    }

    private void OnLimbDamaged(Entity<MedicalStatusComponent> ent, ref LimbDamagedEvent args)
    {
        if (!_net.IsServer)
            return;

        var limb = args.Limb.Comp;

        if (limb.Status.HasFlag(LimbStatusFlags.Splinted) &&
            !limb.Status.HasFlag(LimbStatusFlags.SplintedIndestructible) &&
            args.BruteDelta > 5 &&
            _random.Prob(Math.Clamp((50f + args.BruteDelta.Float() * 2.5f) / 100f, 0f, 1f)))
        {
            limb.Status &= ~LimbStatusFlags.Splinted;
            Dirty(args.Limb);
            _movementSpeed.RefreshMovementSpeedModifiers(args.Body);
            _popup.PopupEntity(Loc.GetString("st-fracture-splint-snap"), args.Body, PopupType.MediumCaution);
        }

        if (args.BruteDelta <= FixedPoint2.Zero)
            return;

        if ((limb.Status & (LimbStatusFlags.Broken | LimbStatusFlags.Destroyed | LimbStatusFlags.Amputated | LimbStatusFlags.Robot | LimbStatusFlags.Synthskin)) != 0)
            return;

        if (TryComp<MedicalStatusComponent>(args.Body, out var status) &&
            (status.NoPermanentDamage || status.HasChemEffect(ChemEffectFlags.ResistFracture)))
        {
            return;
        }

        if (limb.Brute <= limb.MinBrokenDamage)
            return;

        var endurance = _skills.GetSkill(args.Body, EnduranceSkill);
        _armor.GetZoneArmor(args.Body, limb.Zone, out _, out _, out _, out var internalDmg);
        var armor = internalDmg + endurance * 5f;
        var reduced = MedicalArmorHelper.CalculateInternalDamageReduction(
            args.BruteDelta.Float() * 3f,
            armor,
            0f,
            limb.Brute.Float(),
            limb.MaxDamage.Float());

        if (!_random.Prob(Math.Clamp(reduced * 2f / 100f, 0f, 1f)))
            return;

        var denom = Math.Clamp(endurance - 1, 1, 100);
        if (_random.Prob(1f / denom))
            BreakLimb(args.Body, args.Limb);
    }

    public void BreakLimb(EntityUid body, Entity<LimbDamageComponent> limb)
    {
        if (limb.Comp.Status.HasFlag(LimbStatusFlags.Broken))
            return;

        limb.Comp.Status |= LimbStatusFlags.Broken;
        Dirty(limb);

        EnsureComp<ActiveFractureComponent>(body);
        if (limb.Comp.Zone is BodyZone.LeftLeg or BodyZone.RightLeg && !_dismemberment.HasUsableLegs(body))
            _standing.Down(body, dropHeldItems: false);

        _movementSpeed.RefreshMovementSpeedModifiers(body);
        _popup.PopupEntity(Loc.GetString("st-fracture-break"), body, PopupType.MediumCaution);
    }

    public void RepairFracture(EntityUid body, Entity<LimbDamageComponent> limb)
    {
        limb.Comp.Status &= ~(LimbStatusFlags.Broken | LimbStatusFlags.Splinted | LimbStatusFlags.SplintedIndestructible);
        Dirty(limb);

        UpdateActiveFracture(body);
        _movementSpeed.RefreshMovementSpeedModifiers(body);
    }

    private void UpdateActiveFracture(EntityUid body)
    {
        _limbBuffer.Clear();
        _localizedBody.GetLimbs(body, _limbBuffer);
        foreach (var limb in _limbBuffer)
        {
            if (limb.Comp.Status.HasFlag(LimbStatusFlags.Broken))
            {
                EnsureComp<ActiveFractureComponent>(body);
                return;
            }
        }

        RemComp<ActiveFractureComponent>(body);
    }

    private void OnSplintUseInHand(Entity<SplintComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        if (TryStartSplint(args.User, args.User, ent))
            args.Handled = true;
    }

    private void OnSplintAfterInteract(Entity<SplintComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target == null)
            return;

        if (TryStartSplint(args.User, args.Target.Value, ent))
            args.Handled = true;
    }

    private bool TryStartSplint(EntityUid user, EntityUid target, Entity<SplintComponent> splint)
    {
        if (!TryFindSplintableLimb(user, target, out var limb))
        {
            _popup.PopupClient(Loc.GetString("st-splint-not-needed"), user, user);
            return false;
        }

        var skill = _skills.GetSkill(user, MedicalSkill);
        var delay = skill > 0 ? splint.Comp.ApplyDelay * 0.5f : splint.Comp.ApplyDelay;
        if (user == target)
            delay *= 1.5f;

        var ev = new ApplySplintDoAfterEvent
        {
            Zone = limb.Comp.Zone,
        };

        var doAfterArgs = new DoAfterArgs(EntityManager, user, delay, ev, splint, target, splint)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
            DuplicateCondition = DuplicateConditions.SameEvent,
        };

        return _doAfter.TryStartDoAfter(doAfterArgs);
    }

    private bool TryFindSplintableLimb(EntityUid user, EntityUid target, out Entity<LimbDamageComponent> result)
    {
        result = default;
        var zone = TryComp<StoriesTargetingComponent>(user, out var targeting)
            ? targeting.SelectedZone
            : BodyZone.Chest;

        if (!_localizedBody.TryGetLimb(target, zone, out var limb))
            return false;

        if (!limb.Comp.Status.HasFlag(LimbStatusFlags.Broken) ||
            limb.Comp.Status.HasFlag(LimbStatusFlags.Splinted))
        {
            return false;
        }

        result = limb;
        return true;
    }

    private void OnSplintDoAfter(Entity<SplintComponent> ent, ref ApplySplintDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target == null)
            return;

        if (!_localizedBody.TryGetLimb(args.Target.Value, args.Zone, out var limb))
            return;

        if (!limb.Comp.Status.HasFlag(LimbStatusFlags.Broken) || limb.Comp.Status.HasFlag(LimbStatusFlags.Splinted))
            return;

        if (_net.IsServer)
        {
            if (!_stacks.Use(ent, 1))
                return;

            limb.Comp.Status |= LimbStatusFlags.Splinted;
            if (ent.Comp.Indestructible)
                limb.Comp.Status |= LimbStatusFlags.SplintedIndestructible;
            Dirty(limb);

            _movementSpeed.RefreshMovementSpeedModifiers(args.Target.Value);
            _popup.PopupEntity(Loc.GetString("st-splint-applied"), args.Target.Value, args.User, PopupType.Medium);
        }

        args.Handled = true;
    }

    private void OnGetVerbs(Entity<MedicalStatusComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        _limbBuffer.Clear();
        _localizedBody.GetLimbs(ent.Owner, _limbBuffer);
        Entity<LimbDamageComponent>? splinted = null;
        foreach (var limb in _limbBuffer)
        {
            if (limb.Comp.Status.HasFlag(LimbStatusFlags.Splinted))
            {
                splinted = limb;
                break;
            }
        }

        if (splinted == null)
            return;

        var targetLimb = splinted.Value;
        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("st-splint-remove-verb"),
            Act = () =>
            {
                if (!_net.IsServer)
                    return;

                targetLimb.Comp.Status &= ~(LimbStatusFlags.Splinted | LimbStatusFlags.SplintedIndestructible);
                Dirty(targetLimb);
                _movementSpeed.RefreshMovementSpeedModifiers(ent.Owner);
                _popup.PopupEntity(Loc.GetString("st-splint-removed"), ent.Owner, user);
            }
        });
    }

    private void OnFractureMove(Entity<ActiveFractureComponent> ent, ref MoveEvent args)
    {
        if (!_net.IsServer || _standing.IsDown(ent))
            return;

        if (_timing.CurTime < ent.Comp.NextMoveDamageTime)
            return;

        ent.Comp.NextMoveDamageTime = _timing.CurTime + TimeSpan.FromSeconds(2);
        Dirty(ent);

        _limbBuffer.Clear();
        _localizedBody.GetLimbs(ent.Owner, _limbBuffer);

        var leftLegCrippled = false;
        var rightLegCrippled = false;

        foreach (var limb in _limbBuffer)
        {
            var isSevered = (limb.Comp.Status & (LimbStatusFlags.Destroyed | LimbStatusFlags.Amputated)) != 0;
            var isBrokenUnsplinted = limb.Comp.Status.HasFlag(LimbStatusFlags.Broken) &&
                                     !limb.Comp.Status.HasFlag(LimbStatusFlags.Splinted);

            if (isSevered || isBrokenUnsplinted)
            {
                if (limb.Comp.Zone is BodyZone.LeftLeg or BodyZone.LeftFoot)
                    leftLegCrippled = true;
                else if (limb.Comp.Zone is BodyZone.RightLeg or BodyZone.RightFoot)
                    rightLegCrippled = true;
            }

            if (!isBrokenUnsplinted || isSevered)
                continue;

            if (limb.Comp.Zone is BodyZone.LeftArm or BodyZone.LeftHand or BodyZone.RightArm or BodyZone.RightHand &&
                _random.Prob(0.15f))
            {
                var handName = limb.Comp.Zone is BodyZone.LeftArm or BodyZone.LeftHand ? "left" : "right";
                foreach (var hand in _hands.EnumerateHands(ent.Owner))
                {
                    if (hand.Contains(handName, StringComparison.OrdinalIgnoreCase))
                    {
                        _hands.TryDrop(ent.Owner, hand);
                        break;
                    }
                }
            }

            if (_random.Prob(0.15f))
            {
                var physicalZone = BodyZoneHelper.ToPhysicalZone(limb.Comp.Zone);
                _organBuffer.Clear();
                foreach (var (organId, _) in _body.GetBodyOrgans(ent.Owner))
                {
                    if (TryComp<OrganDamageComponent>(organId, out var organ) &&
                        BodyZoneHelper.ToPhysicalZone(organ.Zone) == physicalZone)
                    {
                        _organBuffer.Add((organId, organ));
                    }
                }

                if (_organBuffer.Count > 0)
                {
                    var picked = _random.Pick(_organBuffer);
                    _organs.TakeOrganDamage(ent.Owner, picked, _random.Next(3, 6));
                }
            }

            if (_random.Prob(0.02f))
                _bleeding.AddInternalBleeding(ent, limb, 40f);
        }

        if (leftLegCrippled && rightLegCrippled && _random.Prob(0.02f))
            _stun.TryKnockdown(ent.Owner, TimeSpan.FromSeconds(3), refresh: true);
    }

    private void OnRefreshMovementSpeed(Entity<ActiveFractureComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        _limbBuffer.Clear();
        _localizedBody.GetLimbs(ent.Owner, _limbBuffer);

        var mult = 1f;
        foreach (var limb in _limbBuffer)
        {
            var isBroken = limb.Comp.Status.HasFlag(LimbStatusFlags.Broken);
            var isEschar = limb.Comp.Status.HasFlag(LimbStatusFlags.Eschar);
            var zone = limb.Comp.Zone;

            if (isBroken && zone is BodyZone.LeftLeg or BodyZone.RightLeg or BodyZone.LeftFoot or BodyZone.RightFoot)
            {
                mult *= limb.Comp.Status.HasFlag(LimbStatusFlags.Splinted) ? 0.9f : 0.7f;
            }
            else if (isBroken && zone is BodyZone.Chest or BodyZone.Groin or BodyZone.Head)
            {
                mult *= limb.Comp.Status.HasFlag(LimbStatusFlags.Splinted) ? 0.92f : 0.78f;
            }
            else if (isEschar)
            {
                mult *= 0.92f;
            }
        }

        if (mult < 1f)
            args.ModifySpeed(mult, mult);
    }
}
