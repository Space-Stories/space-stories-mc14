using Content.Shared._RMC14.Medical.Defibrillator;
using Content.Shared._RMC14.Medical.Unrevivable;
using Content.Shared._Stories.Medical.Bleeding;
using Content.Shared._Stories.Medical.BodyZones;
using Content.Shared._Stories.Medical.Damage;
using Content.Shared._Stories.Medical.Pain;
using Content.Shared._Stories.Medical.Surgery;
using Content.Shared._Stories.Medical.Targeting;
using Content.Shared._Stories.Medical.Wounds;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Rejuvenate;
using Content.Shared.Standing;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Shared._Stories.Medical.Dismemberment;

public sealed partial class DismembermentSystem : EntitySystem
{
    private static readonly ProtoId<DamageTypePrototype> AsphyxiationType = "Asphyxiation";

    private static readonly HumanoidVisualLayers[] HeadLayers =
    {
        HumanoidVisualLayers.Head,
        HumanoidVisualLayers.Hair,
        HumanoidVisualLayers.FacialHair,
        HumanoidVisualLayers.Eyes,
        HumanoidVisualLayers.HeadTop,
        HumanoidVisualLayers.HeadSide,
        HumanoidVisualLayers.Snout,
    };

    private static readonly HumanoidVisualLayers[] AllLimbLayers =
    {
        HumanoidVisualLayers.Head,
        HumanoidVisualLayers.Hair,
        HumanoidVisualLayers.FacialHair,
        HumanoidVisualLayers.Eyes,
        HumanoidVisualLayers.HeadTop,
        HumanoidVisualLayers.HeadSide,
        HumanoidVisualLayers.Snout,
        HumanoidVisualLayers.LArm,
        HumanoidVisualLayers.RArm,
        HumanoidVisualLayers.LHand,
        HumanoidVisualLayers.RHand,
        HumanoidVisualLayers.LLeg,
        HumanoidVisualLayers.RLeg,
        HumanoidVisualLayers.LFoot,
        HumanoidVisualLayers.RFoot,
    };

    [Dependency] private BleedingSystem _bleeding = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedHumanoidAppearanceSystem _humanoid = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private LocalizedBodySystem _localizedBody = default!;
    [Dependency] private LocalizedDamageSystem _localizedDamage = default!;
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private RMCUnrevivableSystem _unrevivable = default!;

    private readonly List<Entity<LimbDamageComponent>> _limbBuffer = new();
    private readonly List<string> _handBuffer = new();
    private readonly HumanoidVisualLayers[] _singleLayerBuffer = new HumanoidVisualLayers[1];

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PainComponent, LimbDamagedEvent>(OnLimbDamaged);
        SubscribeLocalEvent<LocalizedBodyComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshMovementSpeed);
        SubscribeLocalEvent<LocalizedBodyComponent, StandAttemptEvent>(OnStandAttempt);
        SubscribeLocalEvent<LocalizedBodyComponent, IsEquippingTargetAttemptEvent>(OnIsEquippingAttempt);
        SubscribeLocalEvent<StoriesTargetingComponent, RejuvenateEvent>(OnRejuvenate);
        SubscribeLocalEvent<LimbProstheticComponent, AfterInteractEvent>(OnProstheticAfterInteract);
        SubscribeLocalEvent<LimbProstheticComponent, AttachProstheticDoAfterEvent>(OnProstheticDoAfter);
    }

    private void OnRejuvenate(Entity<StoriesTargetingComponent> ent, ref RejuvenateEvent args)
    {
        _humanoid.SetLayersVisibility(ent.Owner, AllLimbLayers, true);
        RestoreHand(ent.Owner, BodyZone.LeftHand);
        RestoreHand(ent.Owner, BodyZone.RightHand);
    }

    private void OnLimbDamaged(Entity<PainComponent> ent, ref LimbDamagedEvent args)
    {
        var incomingBrute = args.IncomingBrute > FixedPoint2.Zero ? args.IncomingBrute : args.BruteDelta;
        if (!_net.IsServer || args.Context.NoLimbLoss || incomingBrute <= FixedPoint2.Zero)
            return;

        if (TryComp<MedicalStatusComponent>(args.Body, out var status) && status.NoPermanentDamage)
            return;

        var limb = args.Limb.Comp;
        if ((limb.Status & (LimbStatusFlags.Destroyed | LimbStatusFlags.Amputated)) != 0)
            return;

        if (limb.Zone is BodyZone.Chest or BodyZone.Groin)
            return;

        if (limb.Brute + limb.Burn < limb.MaxDamage)
            return;

        var previousBrute = limb.Brute - args.BruteDelta;
        var wasBroken = (limb.Status & (LimbStatusFlags.Broken | LimbStatusFlags.Robot | LimbStatusFlags.Synthskin)) != 0;

        float cutProb;
        if (incomingBrute >= limb.MaxDamage * 1.5f)
            cutProb = Math.Clamp((incomingBrute.Float() - limb.MaxDamage.Float()) / limb.MaxDamage.Float() * 0.5f, 0.1f, 0.85f);
        else if (previousBrute > FixedPoint2.Zero && wasBroken)
            cutProb = Math.Clamp(incomingBrute.Float() / limb.MaxDamage.Float() * 0.05f, 0f, 1f);
        else
            return;

        if (!_random.Prob(cutProb))
            return;

        if (limb.Zone == BodyZone.Head && _inventory.TryGetSlotEntity(args.Body, "head", out _))
        {
            _inventory.TryUnequip(args.Body, "head", silent: false, force: true);
            return;
        }

        DismemberLimb(args.Body, args.Limb, amputated: false);
    }

    public void DismemberLimb(EntityUid body, Entity<LimbDamageComponent> limb, bool amputated = false)
    {
        if ((limb.Comp.Status & (LimbStatusFlags.Destroyed | LimbStatusFlags.Amputated)) != 0)
            return;

        if (limb.Comp.Zone is BodyZone.Chest or BodyZone.Groin)
            return;

        var hasChildExtremity = limb.Comp.Zone switch
        {
            BodyZone.LeftArm => !IsLimbMissing(body, BodyZone.LeftHand),
            BodyZone.RightArm => !IsLimbMissing(body, BodyZone.RightHand),
            BodyZone.LeftLeg => !IsLimbMissing(body, BodyZone.LeftFoot),
            BodyZone.RightLeg => !IsLimbMissing(body, BodyZone.RightFoot),
            _ => false,
        };

        if (_net.IsServer && MetaData(limb.Owner).EntityPrototype?.ID is { } protoId)
        {
            var coords = _transform.GetMapCoordinates(body);
            var offset = new System.Numerics.Vector2(_random.NextFloat(-0.25f, 0.25f), _random.NextFloat(-0.25f, 0.25f));
            var spawned = Spawn(protoId, coords.Offset(offset));
            var visuals = EnsureComp<SeveredLimbVisualsComponent>(spawned);
            visuals.Zone = limb.Comp.Zone;
            visuals.IsRobot = limb.Comp.Status.HasFlag(LimbStatusFlags.Robot);
            visuals.HasChildExtremity = hasChildExtremity;
            visuals.BruteLevel = GetDamageVisualLevel(limb.Comp.Brute, limb.Comp.MaxDamage);
            visuals.BurnLevel = GetDamageVisualLevel(limb.Comp.Burn, limb.Comp.MaxDamage);

            if (TryComp<HumanoidAppearanceComponent>(body, out var humanoid))
            {
                visuals.SkinColor = humanoid.SkinColor;
                visuals.EyeColor = humanoid.EyeColor;

                if (humanoid.MarkingSet.Markings.TryGetValue(MarkingCategories.Hair, out var hairList) && hairList.Count > 0)
                {
                    visuals.HairStyleId = hairList[0].MarkingId;
                    visuals.HairColor = hairList[0].MarkingColors.Count > 0 ? hairList[0].MarkingColors[0] : Color.Black;
                }

                if (humanoid.MarkingSet.Markings.TryGetValue(MarkingCategories.FacialHair, out var facialList) && facialList.Count > 0)
                {
                    visuals.FacialHairStyleId = facialList[0].MarkingId;
                    visuals.FacialHairColor = facialList[0].MarkingColors.Count > 0 ? facialList[0].MarkingColors[0] : Color.Black;
                }
            }

            Dirty(spawned, visuals);
        }

        MarkSeveredRecursive(body, limb, amputated);

        if (!HasUsableLegs(body))
            _standing.Down(body, dropHeldItems: false);

        if (!amputated &&
            !limb.Comp.Status.HasFlag(LimbStatusFlags.Robot) &&
            limb.Comp.ParentZone is { } parentZone &&
            _localizedBody.TryGetLimb(body, parentZone, out var parentLimb) &&
            (parentLimb.Comp.Status & (LimbStatusFlags.Destroyed | LimbStatusFlags.Amputated)) == 0)
        {
            _bleeding.AddInternalBleeding(body, parentLimb, 40f);
        }

        if (limb.Comp.Zone is BodyZone.Head or BodyZone.Eyes or BodyZone.Mouth)
        {
            EnsureComp<RMCDefibrillatorBlockedComponent>(body);
            _unrevivable.MakeUnrevivable(body);
            var spec = new DamageSpecifier();
            spec.DamageDict[AsphyxiationType] = FixedPoint2.New(200);
            _damageable.TryChangeDamage(body, spec, ignoreResistances: true, interruptsDoAfters: false);
        }

        if (TryComp<LocalizedBodyComponent>(body, out var bodyComp) &&
            TryComp<DamageableComponent>(body, out var damageable))
        {
            _localizedDamage.SyncMobDamage((body, bodyComp), damageable);
        }

        _movementSpeed.RefreshMovementSpeedModifiers(body);
        _popup.PopupEntity(
            Loc.GetString(amputated ? "st-limb-amputated" : "st-limb-severed"),
            body,
            PopupType.LargeCaution);
    }

    private void MarkSeveredRecursive(EntityUid body, Entity<LimbDamageComponent> limb, bool amputated)
    {
        var flags = LimbStatusFlags.Destroyed;
        if (amputated)
            flags |= LimbStatusFlags.Amputated;

        limb.Comp.Status &= ~(LimbStatusFlags.Broken | LimbStatusFlags.Splinted | LimbStatusFlags.SplintedIndestructible);
        limb.Comp.Status |= flags;
        limb.Comp.Brute = FixedPoint2.Zero;
        limb.Comp.Burn = FixedPoint2.Zero;
        Dirty(limb);

        _bleeding.StopExternalBleeding(limb.Owner);
        _bleeding.StopInternalBleeding(limb.Owner);
        if (TryComp<LimbWoundsComponent>(limb.Owner, out var wounds) && wounds.Wounds.Count > 0)
        {
            wounds.Wounds.Clear();
            Dirty(limb.Owner, wounds);
        }

        if (_net.IsServer && _container.TryGetContainer(limb.Owner, "st_cavity", out var cavity))
            _container.EmptyContainer(cavity, destination: Transform(body).Coordinates);

        HideLimbLayers(body, limb.Comp.Zone);

        if (limb.Comp.Zone is BodyZone.LeftHand or BodyZone.RightHand)
        {
            var handName = limb.Comp.Zone == BodyZone.LeftHand ? "left" : "right";
            _handBuffer.Clear();
            foreach (var hand in _hands.EnumerateHands(body))
            {
                if (hand.Contains(handName, StringComparison.OrdinalIgnoreCase))
                    _handBuffer.Add(hand);
            }

            foreach (var hand in _handBuffer)
            {
                _hands.TryDrop(body, hand);
                _hands.RemoveHand(body, hand);
            }
        }

        UnequipZoneSlots(body, limb.Comp.Zone);

        foreach (var childZone in limb.Comp.ChildZones)
        {
            if (_localizedBody.TryGetLimb(body, childZone, out var childLimb) &&
                (childLimb.Comp.Status & (LimbStatusFlags.Destroyed | LimbStatusFlags.Amputated)) == 0)
            {
                MarkSeveredRecursive(body, childLimb, amputated);
            }
        }
    }

    private void UnequipZoneSlots(EntityUid body, BodyZone zone)
    {
        switch (zone)
        {
            case BodyZone.LeftHand or BodyZone.RightHand or BodyZone.LeftArm or BodyZone.RightArm:
                _inventory.TryUnequip(body, "gloves", silent: true, force: true);
                break;
            case BodyZone.LeftFoot or BodyZone.RightFoot or BodyZone.LeftLeg or BodyZone.RightLeg:
                _inventory.TryUnequip(body, "shoes", silent: true, force: true);
                break;
            case BodyZone.Head:
                _inventory.TryUnequip(body, "head", silent: true, force: true);
                _inventory.TryUnequip(body, "eyes", silent: true, force: true);
                _inventory.TryUnequip(body, "mask", silent: true, force: true);
                _inventory.TryUnequip(body, "ears", silent: true, force: true);
                break;
        }
    }

    private void OnIsEquippingAttempt(Entity<LocalizedBodyComponent> ent, ref IsEquippingTargetAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        var slot = args.Slot;
        var blocked = slot switch
        {
            "gloves" => IsLimbMissing(ent.Owner, BodyZone.LeftHand) || IsLimbMissing(ent.Owner, BodyZone.RightHand),
            "shoes" => IsLimbMissing(ent.Owner, BodyZone.LeftFoot) || IsLimbMissing(ent.Owner, BodyZone.RightFoot),
            "head" or "eyes" or "mask" or "ears" => IsLimbMissing(ent.Owner, BodyZone.Head),
            _ => false,
        };

        if (blocked)
            args.Cancel();
    }

    private bool IsLimbMissing(EntityUid body, BodyZone zone)
    {
        return _localizedBody.TryGetLimb(body, zone, out var limb) &&
               (limb.Comp.Status & (LimbStatusFlags.Destroyed | LimbStatusFlags.Amputated)) != 0;
    }

    private bool IsUnsplintedBroken(EntityUid body, BodyZone zone)
    {
        return _localizedBody.TryGetLimb(body, zone, out var limb) &&
               limb.Comp.Status.HasFlag(LimbStatusFlags.Broken) &&
               !limb.Comp.Status.HasFlag(LimbStatusFlags.Splinted);
    }

    public bool HasUsableLegs(EntityUid body)
    {
        var leftUsable = !IsLimbMissing(body, BodyZone.LeftLeg) &&
                         !IsLimbMissing(body, BodyZone.LeftFoot) &&
                         !IsUnsplintedBroken(body, BodyZone.LeftLeg);
        var rightUsable = !IsLimbMissing(body, BodyZone.RightLeg) &&
                          !IsLimbMissing(body, BodyZone.RightFoot) &&
                          !IsUnsplintedBroken(body, BodyZone.RightLeg);
        return leftUsable || rightUsable;
    }

    private void OnStandAttempt(Entity<LocalizedBodyComponent> ent, ref StandAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        if (!HasUsableLegs(ent.Owner))
        {
            args.Cancel();
            _popup.PopupClient(Loc.GetString("st-limb-cannot-stand"), ent.Owner, ent.Owner);
        }
    }

    private void RestoreHand(EntityUid body, BodyZone zone)
    {
        if (zone is not (BodyZone.LeftHand or BodyZone.RightHand))
            return;

        var handName = zone == BodyZone.LeftHand ? "left" : "right";
        foreach (var existing in _hands.EnumerateHands(body))
        {
            if (existing.Contains(handName, StringComparison.OrdinalIgnoreCase))
                return;
        }

        var location = zone == BodyZone.LeftHand ? HandLocation.Left : HandLocation.Right;
        _hands.AddHand(body, handName, location);
    }

    public void RestoreLimbLayers(EntityUid body, BodyZone zone)
    {
        if (zone == BodyZone.Head)
        {
            _humanoid.SetLayersVisibility(body, HeadLayers, true);
            return;
        }

        if (GetVisualLayer(zone) is { } layer)
        {
            _singleLayerBuffer[0] = layer;
            _humanoid.SetLayersVisibility(body, _singleLayerBuffer, true);
        }
    }

    private void HideLimbLayers(EntityUid body, BodyZone zone)
    {
        if (zone == BodyZone.Head)
        {
            _humanoid.SetLayersVisibility(body, HeadLayers, false);
            return;
        }

        if (GetVisualLayer(zone) is { } layer)
        {
            _singleLayerBuffer[0] = layer;
            _humanoid.SetLayersVisibility(body, _singleLayerBuffer, false);
        }
    }

    private static HumanoidVisualLayers? GetVisualLayer(BodyZone zone)
    {
        return zone switch
        {
            BodyZone.Head => HumanoidVisualLayers.Head,
            BodyZone.LeftArm => HumanoidVisualLayers.LArm,
            BodyZone.RightArm => HumanoidVisualLayers.RArm,
            BodyZone.LeftHand => HumanoidVisualLayers.LHand,
            BodyZone.RightHand => HumanoidVisualLayers.RHand,
            BodyZone.LeftLeg => HumanoidVisualLayers.LLeg,
            BodyZone.RightLeg => HumanoidVisualLayers.RLeg,
            BodyZone.LeftFoot => HumanoidVisualLayers.LFoot,
            BodyZone.RightFoot => HumanoidVisualLayers.RFoot,
            _ => null,
        };
    }

    private void OnRefreshMovementSpeed(Entity<LocalizedBodyComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        _limbBuffer.Clear();
        _localizedBody.GetLimbs(ent.Owner, _limbBuffer);

        var mult = 1f;
        var missingLegs = 0;
        var brokenLegs = 0;
        var splintedLegs = 0;

        foreach (var limb in _limbBuffer)
        {
            var status = limb.Comp.Status;
            var severed = (status & (LimbStatusFlags.Destroyed | LimbStatusFlags.Amputated)) != 0;
            var zone = limb.Comp.Zone;

            if (severed)
            {
                if (zone is BodyZone.LeftLeg or BodyZone.RightLeg)
                {
                    missingLegs++;
                    mult *= 0.55f;
                }
                else if (zone is BodyZone.LeftFoot or BodyZone.RightFoot)
                {
                    mult *= 0.75f;
                }
                continue;
            }

            if (zone is BodyZone.LeftLeg or BodyZone.RightLeg && status.HasFlag(LimbStatusFlags.Broken))
            {
                if (status.HasFlag(LimbStatusFlags.Splinted))
                {
                    splintedLegs++;
                    mult *= 0.80f;
                }
                else
                {
                    brokenLegs++;
                    mult *= 0.65f;
                }
            }
        }

        if (missingLegs >= 2 || (missingLegs + brokenLegs) >= 2)
            mult = Math.Min(mult, 0.50f);

        if (mult < 1f)
            args.ModifySpeed(mult, mult);
    }

    private void OnProstheticAfterInteract(Entity<LimbProstheticComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (!_localizedBody.TryGetLimb(target, ent.Comp.Zone, out var limb))
            return;

        if (!limb.Comp.Status.HasFlag(LimbStatusFlags.Amputated))
        {
            if (limb.Comp.Status.HasFlag(LimbStatusFlags.Destroyed))
                _popup.PopupClient(Loc.GetString("st-prosthetic-need-stump"), args.User, args.User);
            else
                _popup.PopupClient(Loc.GetString("st-prosthetic-still-attached"), args.User, args.User);
            return;
        }

        args.Handled = true;

        var ev = new AttachProstheticDoAfterEvent { Zone = ent.Comp.Zone };
        var doAfterArgs = new DoAfterArgs(EntityManager, args.User, ent.Comp.AttachDelay, ev, ent, target, ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
            DuplicateCondition = DuplicateConditions.SameEvent,
        };

        _doAfter.TryStartDoAfter(doAfterArgs);
    }

    private void OnProstheticDoAfter(Entity<LimbProstheticComponent> ent, ref AttachProstheticDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;

        if (!_localizedBody.TryGetLimb(target, args.Zone, out var limb))
            return;

        if (!limb.Comp.Status.HasFlag(LimbStatusFlags.Amputated))
            return;

        if (_net.IsServer)
        {
            RobotizeLimbRecursive(target, limb, uncalibrated: true);

            var surgeryState = EnsureComp<LimbSurgeryStateComponent>(limb.Owner);
            surgeryState.ProstheticStage = 1;
            Dirty(limb.Owner, surgeryState);

            if (TryComp<LocalizedBodyComponent>(target, out var bodyComp) &&
                TryComp<DamageableComponent>(target, out var damageable))
            {
                _localizedDamage.SyncMobDamage((target, bodyComp), damageable);
            }

            _movementSpeed.RefreshMovementSpeedModifiers(target);
            _popup.PopupEntity(Loc.GetString("st-prosthetic-connected"), target, args.User, PopupType.Medium);
            QueueDel(ent);
        }

        args.Handled = true;
    }

    private void RobotizeLimbRecursive(EntityUid body, Entity<LimbDamageComponent> limb, bool uncalibrated)
    {
        limb.Comp.Status &= ~(
            LimbStatusFlags.Organic |
            LimbStatusFlags.Destroyed |
            LimbStatusFlags.Amputated |
            LimbStatusFlags.Broken |
            LimbStatusFlags.Splinted |
            LimbStatusFlags.SplintedIndestructible |
            LimbStatusFlags.ThirdDegreeBurns |
            LimbStatusFlags.Eschar);
        limb.Comp.Status |= LimbStatusFlags.Robot;
        if (uncalibrated)
            limb.Comp.Status |= LimbStatusFlags.UncalibratedProsthetic;
        limb.Comp.Brute = FixedPoint2.Zero;
        limb.Comp.Burn = FixedPoint2.Zero;
        Dirty(limb);

        RestoreLimbLayers(body, limb.Comp.Zone);
        RestoreHand(body, limb.Comp.Zone);

        foreach (var childZone in limb.Comp.ChildZones)
        {
            if (_localizedBody.TryGetLimb(body, childZone, out var childLimb))
                RobotizeLimbRecursive(body, childLimb, uncalibrated);
        }
    }

    private static byte GetDamageVisualLevel(FixedPoint2 dmg, FixedPoint2 max)
    {
        if (dmg <= FixedPoint2.Zero || max <= FixedPoint2.Zero)
            return 0;

        var ratio = dmg.Float() / max.Float();
        if (ratio >= 0.66f)
            return 3;
        if (ratio >= 0.33f)
            return 2;
        return 1;
    }
}
