using Content.Shared._RMC14.Marines.Skills;
using Content.Shared._RMC14.Medical.Defibrillator;
using Content.Shared._RMC14.Medical.Surgery;
using Content.Shared._RMC14.Medical.Surgery.Tools;
using Content.Shared._RMC14.Medical.Unrevivable;
using Content.Shared._RMC14.Xenonids.Parasite;
using Content.Shared._Stories.Medical.Bleeding;
using Content.Shared._Stories.Medical.BodyZones;
using Content.Shared._Stories.Medical.Damage;
using Content.Shared._Stories.Medical.Dismemberment;
using Content.Shared._Stories.Medical.Eschar;
using Content.Shared._Stories.Medical.Fractures;
using Content.Shared._Stories.Medical.Organs;
using Content.Shared._Stories.Medical.Pain;
using Content.Shared._Stories.Medical.Shrapnel;
using Content.Shared._Stories.Medical.Targeting;
using Content.Shared._Stories.Medical.Wounds;
using Content.Shared.Bed.Sleep;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.Buckle.Components;
using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Item;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Standing;
using Content.Shared.Tools.Components;
using Content.Shared.Tools.Systems;
using Content.Shared.Traits.Assorted;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Shared._Stories.Medical.Surgery;

public sealed partial class StoriesSurgerySystem : EntitySystem
{
    private static readonly EntProtoId<SkillDefinitionComponent> SurgerySkill = "RMCSkillSurgery";
    private static readonly TimeSpan OpenIncisionTick = TimeSpan.FromSeconds(2);

    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private BleedingSystem _bleeding = default!;
    [Dependency] private SharedBodySystem _body = default!;
    [Dependency] private BoneGelSystem _boneGel = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private DismembermentSystem _dismemberment = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private EmbeddedObjectsSystem _embedded = default!;
    [Dependency] private EscharSystem _eschar = default!;
    [Dependency] private FractureSystem _fracture = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private LocalizedBodySystem _localizedBody = default!;
    [Dependency] private LocalizedDamageSystem _localizedDamage = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private OrganDamageSystem _organs = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SkillsSystem _skills = default!;
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedToolSystem _tool = default!;
    [Dependency] private RMCUnrevivableSystem _unrevivable = default!;

    private readonly List<Entity<LimbDamageComponent>> _limbBuffer = new();
    private readonly List<SurgeryStepOption> _optionsBuffer = new();
    private TimeSpan _nextIncisionCheck;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CMScalpelComponent, AfterInteractEvent>(OnToolAfterInteract);
        SubscribeLocalEvent<CMHemostatComponent, AfterInteractEvent>(OnToolAfterInteract);
        SubscribeLocalEvent<CMRetractorComponent, AfterInteractEvent>(OnToolAfterInteract);
        SubscribeLocalEvent<CMBoneSawComponent, AfterInteractEvent>(OnToolAfterInteract);
        SubscribeLocalEvent<CMBoneSetterComponent, AfterInteractEvent>(OnToolAfterInteract);
        SubscribeLocalEvent<CMBoneGelComponent, AfterInteractEvent>(OnToolAfterInteract);
        SubscribeLocalEvent<CMCauteryComponent, AfterInteractEvent>(OnToolAfterInteract);
        SubscribeLocalEvent<CMSurgicalDrillComponent, AfterInteractEvent>(OnToolAfterInteract);
        SubscribeLocalEvent<FixOVeinComponent, AfterInteractEvent>(OnToolAfterInteract);

        SubscribeLocalEvent<LocalizedBodyComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<LocalizedBodyComponent, SurgeryDoAfterEvent>(OnSurgeryDoAfter);
        SubscribeLocalEvent<MedicalStatusComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSurgerySpeed);
        SubscribeNetworkEvent<SelectSurgeryStepEvent>(OnSelectSurgeryStep);
    }

    private void OnRefreshSurgerySpeed(Entity<MedicalStatusComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        _limbBuffer.Clear();
        _localizedBody.GetLimbs(ent.Owner, _limbBuffer);

        var mult = 1f;
        foreach (var limb in _limbBuffer)
        {
            if (TryComp<LimbSurgeryStateComponent>(limb, out var state) && state.IncisionOpen)
            {
                mult = Math.Min(mult, state.SkinRetracted || state.BoneSawed ? 0.60f : 0.75f);
            }
        }

        if (mult < 1f)
            args.ModifySpeed(mult, mult);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!_net.IsServer)
            return;

        var curTime = _timing.CurTime;
        if (curTime < _nextIncisionCheck)
            return;

        _nextIncisionCheck = curTime + OpenIncisionTick;

        var query = EntityQueryEnumerator<LocalizedBodyComponent>();
        while (query.MoveNext(out var mob, out _))
        {
            if (_mobState.IsDead(mob) || _standing.IsDown(mob))
                continue;

            if (TryComp<BuckleComponent>(mob, out var buckle) && buckle.Buckled)
                continue;

            _limbBuffer.Clear();
            _localizedBody.GetLimbs(mob, _limbBuffer);
            foreach (var limb in _limbBuffer)
            {
                if (!TryComp<LimbSurgeryStateComponent>(limb, out var state) || !state.IncisionOpen)
                    continue;

                _bleeding.AddExternalBleeding(mob, limb, 1.5f);
                _localizedDamage.ApplyLimbDamage(mob, limb, FixedPoint2.New(1.5f), FixedPoint2.Zero);
                _popup.PopupEntity(Loc.GetString("st-surgery-open-incision-move"), mob, mob, PopupType.MediumCaution);
                break;
            }
        }
    }

    private void OnInteractUsing(Entity<LocalizedBodyComponent> target, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (GetToolKind(args.Used) != SurgeryToolKind.None)
        {
            if (CanOperateOn(target.Owner) &&
                !HasComp<WoundTreaterComponent>(args.Used) &&
                !HasComp<CMScalpelComponent>(args.Used) &&
                !HasComp<CMHemostatComponent>(args.Used) &&
                !HasComp<CMRetractorComponent>(args.Used) &&
                !HasComp<CMBoneSawComponent>(args.Used) &&
                !HasComp<CMBoneSetterComponent>(args.Used) &&
                !HasComp<CMBoneGelComponent>(args.Used) &&
                !HasComp<CMCauteryComponent>(args.Used) &&
                !HasComp<CMSurgicalDrillComponent>(args.Used))
            {
                TryStartToolSurgery(args.User, target.Owner, args.Used, out var handled);
                args.Handled = handled;
            }
            return;
        }

        if (!CanOperateOn(target.Owner))
            return;

        var zone = TryComp<StoriesTargetingComponent>(args.User, out var targeting)
            ? targeting.SelectedZone
            : BodyZone.Chest;

        if (!_localizedBody.TryGetLimb(target.AsNullable(), zone, out var limb))
            return;

        if (!TryComp<LimbSurgeryStateComponent>(limb, out var state))
            return;

        var isSevered = (limb.Comp.Status & (LimbStatusFlags.Destroyed | LimbStatusFlags.Amputated)) != 0;
        if (limb.Comp.Zone == BodyZone.Head &&
            isSevered &&
            state.StumpPrepared &&
            IsHeadEntity(args.Used))
        {
            args.Handled = true;
            StartSurgeryDoAfter(args.User, target.Owner, args.Used, BodyZone.Head, SurgeryStepId.ReattachHead);
            return;
        }

        if (state.CavityCreated &&
            HasComp<ItemComponent>(args.Used) &&
            !HasCavityItem(limb.Owner) &&
            CanFitInCavity(limb.Comp.Zone, args.Used))
        {
            args.Handled = true;
            StartSurgeryDoAfter(args.User, target.Owner, args.Used, limb.Comp.Zone, SurgeryStepId.PlaceCavityItem);
        }
    }

    private bool IsHeadEntity(EntityUid entity)
    {
        return (TryComp<BodyPartComponent>(entity, out var part) && part.PartType == BodyPartType.Head) ||
               (TryComp<LimbDamageComponent>(entity, out var limb) && limb.Zone == BodyZone.Head);
    }

    private bool HasCavityItem(EntityUid limbUid)
    {
        return _container.TryGetContainer(limbUid, "st_cavity", out var container) &&
               container.ContainedEntities.Count > 0;
    }

    private bool CanFitInCavity(BodyZone zone, EntityUid itemUid)
    {
        if (!TryComp<ItemComponent>(itemUid, out var item))
            return false;

        return zone switch
        {
            BodyZone.Head => item.Size == "Tiny",
            BodyZone.Groin => item.Size == "Tiny" || item.Size == "Small",
            BodyZone.Chest => item.Size == "Tiny" || item.Size == "Small" || item.Size == "Normal",
            _ => false,
        };
    }

    private void OnToolAfterInteract<T>(Entity<T> tool, ref AfterInteractEvent args) where T : IComponent
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (!HasComp<LocalizedBodyComponent>(target))
            return;

        if (!CanOperateOn(target))
        {
            _popup.PopupClient(Loc.GetString("st-surgery-need-down"), args.User, args.User);
            return;
        }

        TryStartToolSurgery(args.User, target, tool.Owner, out var handled);
        args.Handled = handled;
    }

    public bool TryStartItemSurgery(EntityUid user, EntityUid target, EntityUid item)
    {
        if (!HasComp<LocalizedBodyComponent>(target) || !CanOperateOn(target))
            return false;

        var kind = GetToolKind(item);
        if (kind == SurgeryToolKind.None)
            return false;

        var zone = TryComp<StoriesTargetingComponent>(user, out var targeting)
            ? targeting.SelectedZone
            : BodyZone.Chest;

        if (!_localizedBody.TryGetLimb(target, zone, out var limb))
            return false;

        if (IsZoneBlockedByClothing(target, zone, out _))
            return false;

        _optionsBuffer.Clear();
        GetValidSteps(target, limb, zone, kind, _optionsBuffer);
        if (_optionsBuffer.Count == 0)
            return false;

        return TryStartToolSurgery(user, target, item, out _);
    }

    private bool IsZoneBlockedByClothing(EntityUid target, BodyZone zone, out string popupKey)
    {
        popupKey = string.Empty;
        if (zone is BodyZone.Chest or BodyZone.Groin &&
            _inventory.TryGetSlotEntity(target, "outerClothing", out _))
        {
            popupKey = "st-surgery-remove-armor";
            return true;
        }

        if (zone is BodyZone.Head or BodyZone.Eyes or BodyZone.Mouth &&
            _inventory.TryGetSlotEntity(target, "head", out _))
        {
            popupKey = "st-surgery-remove-helmet";
            return true;
        }

        return false;
    }

    private bool TryStartToolSurgery(EntityUid user, EntityUid target, EntityUid tool, out bool handled)
    {
        handled = false;

        var kind = GetToolKind(tool);
        if (kind == SurgeryToolKind.None)
            return false;

        var zone = TryComp<StoriesTargetingComponent>(user, out var targeting)
            ? targeting.SelectedZone
            : BodyZone.Chest;

        if (!_localizedBody.TryGetLimb(target, zone, out var limb))
            return false;

        handled = true;

        if (IsZoneBlockedByClothing(target, zone, out var blockPopup))
        {
            _popup.PopupClient(Loc.GetString(blockPopup), target, user, PopupType.SmallCaution);
            return false;
        }

        _optionsBuffer.Clear();
        GetValidSteps(target, limb, zone, kind, _optionsBuffer);

        if (_optionsBuffer.Count == 0)
        {
            _popup.PopupClient(Loc.GetString("st-surgery-no-steps"), user, user);
            return false;
        }

        if (_optionsBuffer.Count == 1 && !IsAmputationStep(_optionsBuffer[0].StepId))
        {
            StartSurgeryDoAfter(user, target, tool, limb.Comp.Zone, _optionsBuffer[0].StepId);
            return true;
        }

        if (_net.IsServer)
        {
            var ev = new OpenSurgeryRadialEvent(
                GetNetEntity(target),
                GetNetEntity(tool),
                limb.Comp.Zone,
                new List<SurgeryStepOption>(_optionsBuffer));
            RaiseNetworkEvent(ev, user);
        }

        return true;
    }

    private void OnSelectSurgeryStep(SelectSurgeryStepEvent msg, EntitySessionEventArgs args)
    {
        if (!_net.IsServer || args.SenderSession.AttachedEntity is not { } user)
            return;

        if (!TryGetEntity(msg.Target, out var target) || !TryGetEntity(msg.Tool, out var tool))
            return;

        if (!HasComp<LocalizedBodyComponent>(target.Value) || !CanOperateOn(target.Value))
            return;

        if (!_hands.IsHolding(user, tool.Value, out _) && !HasComp<WoundTreaterComponent>(tool.Value))
            return;

        if (!_interaction.InRangeUnobstructed(user, target.Value))
            return;

        var kind = GetToolKind(tool.Value);
        if (kind == SurgeryToolKind.None)
            return;

        if (!_localizedBody.TryGetLimb(target.Value, msg.Zone, out var limb))
            return;

        if (IsZoneBlockedByClothing(target.Value, msg.Zone, out var blockPopup))
        {
            _popup.PopupEntity(Loc.GetString(blockPopup), target.Value, user, PopupType.SmallCaution);
            return;
        }

        _optionsBuffer.Clear();
        GetValidSteps(target.Value, limb, msg.Zone, kind, _optionsBuffer);

        var isValid = false;
        foreach (var opt in _optionsBuffer)
        {
            if (opt.StepId == msg.StepId)
            {
                isValid = true;
                break;
            }
        }

        if (!isValid)
            return;

        StartSurgeryDoAfter(user, target.Value, tool.Value, limb.Comp.Zone, msg.StepId);
    }

    private void StartSurgeryDoAfter(
        EntityUid user,
        EntityUid target,
        EntityUid tool,
        BodyZone zone,
        SurgeryStepId stepId)
    {
        var delay = stepId switch
        {
            SurgeryStepId.TightenProsthetic => TimeSpan.FromSeconds(3.0),
            SurgeryStepId.CalibrateProsthetic => TimeSpan.FromSeconds(2.5),
            _ => TimeSpan.FromSeconds(3),
        };
        var skill = _skills.GetSkill(user, SurgerySkill);
        if (skill > 0)
            delay *= Math.Max(0.4f, 1f - skill * 0.15f);

        GetToolKind(tool, out var toolMult, out _);
        if (stepId == SurgeryStepId.RetractSkin && GetToolKind(tool) == SurgeryToolKind.Scalpel)
            toolMult = Math.Max(toolMult, 1.6f);
        delay *= toolMult;

        if (IsOnOperatingTable(target))
            delay *= 0.75f;
        else if (TryComp<BuckleComponent>(target, out var buckle) && buckle.Buckled)
            delay *= 1.33f;
        else
            delay *= 1.67f;

        var ev = new SurgeryDoAfterEvent
        {
            Zone = zone,
            StepId = stepId,
        };

        var doAfterArgs = new DoAfterArgs(EntityManager, user, delay, ev, target, target, tool)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
            DuplicateCondition = DuplicateConditions.SameEvent,
            TargetEffect = "RMCEffectHealBusy",
        };

        if (_doAfter.TryStartDoAfter(doAfterArgs))
            _audio.PlayPredicted(GetPreopSound(tool, stepId), target, user);
    }

    private SoundSpecifier GetPreopSound(EntityUid tool, SurgeryStepId stepId)
    {
        var path = stepId switch
        {
            SurgeryStepId.FixOrgan or SurgeryStepId.RemoveLarva or SurgeryStepId.TreatHematoma or SurgeryStepId.MendEyes
                => "/Audio/_RMC14/Medical/Surgery/organ1.ogg",
            _ => GetToolKind(tool) switch
            {
                SurgeryToolKind.Scalpel => "/Audio/_RMC14/Medical/Surgery/scalpel1.ogg",
                SurgeryToolKind.Hemostat => "/Audio/_RMC14/Medical/Surgery/hemostat1.ogg",
                SurgeryToolKind.Retractor => "/Audio/_RMC14/Medical/Surgery/retractor1.ogg",
                SurgeryToolKind.BoneSaw or SurgeryToolKind.SurgicalDrill => "/Audio/_RMC14/Medical/Surgery/saw.ogg",
                SurgeryToolKind.Cautery => "/Audio/_RMC14/Medical/Surgery/cautery1.ogg",
                SurgeryToolKind.Suture or SurgeryToolKind.Gauze => "/Audio/_RMC14/Medical/bandage.ogg",
                _ => "/Audio/_RMC14/Medical/ointment.ogg",
            },
        };
        return new SoundPathSpecifier(path);
    }

    private static SoundSpecifier GetSuccessSound(SurgeryStepId stepId)
    {
        var path = stepId switch
        {
            SurgeryStepId.OpenIncision or SurgeryStepId.CutMuscle or SurgeryStepId.SeparateCorneas
                => "/Audio/_RMC14/Medical/Surgery/scalpel2.ogg",
            SurgeryStepId.ClampBleeders or SurgeryStepId.LiftCorneas or SurgeryStepId.TightenProsthetic
                => "/Audio/_RMC14/Medical/Surgery/hemostat1.ogg",
            SurgeryStepId.RetractSkin or SurgeryStepId.PryRibcage or SurgeryStepId.OpenEyes
                => "/Audio/_RMC14/Medical/Surgery/retractor2.ogg",
            SurgeryStepId.CloseIncision or SurgeryStepId.CauterizeIncision or SurgeryStepId.CloseCavity or SurgeryStepId.CloseHeadReattach or SurgeryStepId.CloseEyes or SurgeryStepId.CloseStump
                => "/Audio/_RMC14/Medical/Surgery/cautery2.ogg",
            SurgeryStepId.MendBones or SurgeryStepId.SetBones or SurgeryStepId.SealBones or SurgeryStepId.CloseRibcage or SurgeryStepId.FixInternalBleeding
                => "/Audio/_RMC14/Medical/bandage.ogg",
            _ => "/Audio/_RMC14/Medical/Surgery/organ2.ogg",
        };
        return new SoundPathSpecifier(path);
    }

    private void OnSurgeryDoAfter(Entity<LocalizedBodyComponent> target, ref SurgeryDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Used is not { } tool)
            return;

        if (!_net.IsServer)
        {
            args.Handled = true;
            return;
        }

        var zone = args.Zone;
        if (!_localizedBody.TryGetLimb(target.Owner, zone, out var limb))
            return;

        if (args.StepId == SurgeryStepId.ReattachHead)
        {
            if (limb.Comp.Zone == BodyZone.Head &&
                (limb.Comp.Status & (LimbStatusFlags.Destroyed | LimbStatusFlags.Amputated)) != 0 &&
                TryComp<LimbSurgeryStateComponent>(limb, out var headState) &&
                headState.StumpPrepared &&
                IsHeadEntity(tool))
            {
                ExecuteReattachHead(args.User, target.Owner, limb, tool);
                args.Handled = true;
            }
            return;
        }

        if (args.StepId == SurgeryStepId.PlaceCavityItem)
        {
            if (TryComp<LimbSurgeryStateComponent>(limb, out var cavState) &&
                cavState.CavityCreated &&
                !HasCavityItem(limb.Owner) &&
                CanFitInCavity(limb.Comp.Zone, tool))
            {
                ExecutePlaceCavityItem(args.User, target.Owner, limb, tool);
                args.Handled = true;
            }
            return;
        }

        var kind = GetToolKind(tool, out _, out var extraFailChance);
        if (kind == SurgeryToolKind.None)
            return;

        _optionsBuffer.Clear();
        GetValidSteps(target.Owner, limb, args.Zone, kind, _optionsBuffer);
        var stillValid = false;
        foreach (var opt in _optionsBuffer)
        {
            if (opt.StepId == args.StepId)
            {
                stillValid = true;
                break;
            }
        }

        if (!stillValid)
            return;

        var onTable = IsOnOperatingTable(target.Owner);
        var sleeping = HasComp<SleepingComponent>(target.Owner) ||
                       HasComp<ForcedSleepingStatusEffectComponent>(target.Owner);

        if (!_mobState.IsDead(target.Owner) && !sleeping)
        {
            var requiredPainReduction = GetRequiredPainReduction(args.StepId);
            if (requiredPainReduction > 0f &&
                TryComp<PainComponent>(target.Owner, out var pain) &&
                pain.FeelsPain &&
                requiredPainReduction > pain.PainReduction)
            {
                var painFailProb = Math.Clamp((requiredPainReduction - pain.PainReduction) * 0.015f, 0f, 0.75f);
                if (_random.Prob(painFailProb))
                {
                    _localizedDamage.ApplyLimbDamage(target.Owner, limb, FixedPoint2.New(10), FixedPoint2.Zero);
                    _bleeding.AddExternalBleeding(target.Owner, limb, 5f);
                    _audio.PlayPvs("/Audio/_RMC14/Medical/Surgery/organ2.ogg", target.Owner);
                    _popup.PopupEntity(Loc.GetString("st-surgery-fail-pain"), target.Owner, args.User, PopupType.LargeCaution);
                    args.Handled = true;
                    return;
                }
            }
        }

        if (extraFailChance > 0f)
        {
            var adjustedFail = onTable ? extraFailChance * 0.5f : extraFailChance;
            if (_random.Prob(adjustedFail))
            {
                _localizedDamage.ApplyLimbDamage(target.Owner, limb, FixedPoint2.New(8), FixedPoint2.Zero);
                _bleeding.AddExternalBleeding(target.Owner, limb, 4f);
                _audio.PlayPvs("/Audio/_RMC14/Medical/Surgery/organ2.ogg", target.Owner);
                _popup.PopupEntity(Loc.GetString("st-surgery-fail-improvised"), target.Owner, args.User, PopupType.LargeCaution);
                args.Handled = true;
                return;
            }
        }

        ExecuteStep(args.User, target.Owner, limb, args.StepId, tool);
        args.Handled = true;
    }

    private bool CanOperateOn(EntityUid target)
    {
        return _standing.IsDown(target) || _mobState.IsDead(target) || IsOnOperatingTable(target);
    }

    private bool IsOnOperatingTable(EntityUid target)
    {
        return TryComp<BuckleComponent>(target, out var buckle) &&
               buckle.Buckled &&
               buckle.BuckledTo is { } table &&
               HasComp<CMOperatingTableComponent>(table);
    }

    private static bool IsAmputationStep(SurgeryStepId stepId)
    {
        return stepId is SurgeryStepId.AmputateLimb or SurgeryStepId.CutMuscle;
    }

    private static float GetRequiredPainReduction(SurgeryStepId stepId)
    {
        return stepId switch
        {
            SurgeryStepId.OpenIncision or SurgeryStepId.ClampBleeders or SurgeryStepId.RetractSkin => 40f,
            SurgeryStepId.CloseIncision or SurgeryStepId.CauterizeIncision => 0f,
            SurgeryStepId.AmputateLimb or SurgeryStepId.CutMuscle or SurgeryStepId.ReattachHead or SurgeryStepId.MendHeadConnections => 120f,
            _ => 80f,
        };
    }

    public SurgeryToolKind GetToolKind(EntityUid tool)
    {
        return GetToolKind(tool, out _, out _);
    }

    public SurgeryToolKind GetToolKind(EntityUid tool, out float durationMult, out float extraFailChance)
    {
        durationMult = 1f;
        extraFailChance = 0f;

        if (HasComp<FixOVeinComponent>(tool))
            return SurgeryToolKind.Suture;
        if (HasComp<CMScalpelComponent>(tool))
        {
            if (MetaData(tool).EntityPrototype?.ID == "CMScalpelPICT")
                durationMult = 1.2f;
            return SurgeryToolKind.Scalpel;
        }
        if (HasComp<CMHemostatComponent>(tool))
            return SurgeryToolKind.Hemostat;
        if (HasComp<CMRetractorComponent>(tool))
            return SurgeryToolKind.Retractor;
        if (HasComp<CMBoneSawComponent>(tool))
            return SurgeryToolKind.BoneSaw;
        if (HasComp<CMBoneSetterComponent>(tool))
            return SurgeryToolKind.BoneSetter;
        if (HasComp<CMBoneGelComponent>(tool))
            return SurgeryToolKind.BoneGel;
        if (HasComp<CMCauteryComponent>(tool))
            return SurgeryToolKind.Cautery;
        if (HasComp<CMSurgicalDrillComponent>(tool))
            return SurgeryToolKind.SurgicalDrill;
        if (TryComp<WoundTreaterComponent>(tool, out var treater))
        {
            if (treater.IsSuture)
                return SurgeryToolKind.Suture;
            if (treater.Wound == WoundType.Brute)
                return SurgeryToolKind.Gauze;
            if (treater.Wound == WoundType.Burn)
                return SurgeryToolKind.Ointment;
        }

        if (TryComp<ToolComponent>(tool, out var toolComp))
        {
            if (_tool.HasQuality(tool, "Sawing", toolComp))
            {
                durationMult = 1.5f;
                extraFailChance = 0.15f;
                return SurgeryToolKind.BoneSaw;
            }
            if (_tool.HasQuality(tool, "Prying", toolComp))
            {
                durationMult = 1.4f;
                extraFailChance = 0.10f;
                return SurgeryToolKind.Retractor;
            }
            if (_tool.HasQuality(tool, "Cutting", toolComp))
            {
                durationMult = 1.4f;
                extraFailChance = 0.10f;
                return SurgeryToolKind.Hemostat;
            }
            if (_tool.HasQuality(tool, "Welding", toolComp))
            {
                durationMult = 1.5f;
                extraFailChance = 0.15f;
                return SurgeryToolKind.Cautery;
            }
            if (_tool.HasQuality(tool, "Screwing", toolComp))
            {
                durationMult = 1.5f;
                extraFailChance = 0.15f;
                return SurgeryToolKind.SurgicalDrill;
            }
            if (_tool.HasQuality(tool, "Anchoring", toolComp))
            {
                durationMult = 1.4f;
                extraFailChance = 0.10f;
                return SurgeryToolKind.BoneSetter;
            }
        }

        if (TryComp<MeleeWeaponComponent>(tool, out var melee) &&
            melee.Damage.DamageDict.TryGetValue("Slash", out var slash) &&
            slash > FixedPoint2.Zero)
        {
            durationMult = 1.4f;
            extraFailChance = 0.10f;
            return SurgeryToolKind.Scalpel;
        }

        return SurgeryToolKind.None;
    }

    public void GetValidSteps(
        EntityUid target,
        Entity<LimbDamageComponent> limb,
        BodyZone zone,
        SurgeryToolKind tool,
        List<SurgeryStepOption> output)
    {
        output.Clear();
        TryComp<LimbSurgeryStateComponent>(limb, out var state);

        var open = state?.IncisionOpen ?? false;
        var clamped = state?.BleedersClamped ?? false;
        var retracted = state?.SkinRetracted ?? false;
        var sawed = state?.BoneSawed ?? false;
        var cavityOpen = state?.CavityOpen ?? false;
        var bonePrepared = state?.BonePrepared ?? false;
        var boneAligned = state?.BoneAligned ?? false;
        var stumpPrepared = state?.StumpPrepared ?? false;
        var cavityCreated = state?.CavityCreated ?? false;
        var headReattaching = state?.HeadReattaching ?? false;
        var headConnectionsMended = state?.HeadConnectionsMended ?? false;
        var corneaStage = state?.CorneaStage ?? 0;
        var amputationStage = state?.AmputationStage ?? 0;
        var stumpStage = state?.StumpStage ?? 0;
        var prostheticStage = state?.ProstheticStage ?? 0;

        var isRobot = limb.Comp.Status.HasFlag(LimbStatusFlags.Robot);
        var isDestroyed = (limb.Comp.Status & (LimbStatusFlags.Destroyed | LimbStatusFlags.Amputated)) != 0;
        var isAmputated = limb.Comp.Status.HasFlag(LimbStatusFlags.Amputated);
        var hasIb = TryComp<LimbBleedingComponent>(limb, out var bleed) && bleed.InternalLoss > 0f;
        var hasEmbedded = TryComp<EmbeddedObjectsComponent>(limb, out var emb) && emb.Items.Count > 0;
        var hasCavityItem = HasCavityItem(limb.Owner);
        var isBroken = limb.Comp.Status.HasFlag(LimbStatusFlags.Broken);
        var hasEschar = limb.Comp.Status.HasFlag(LimbStatusFlags.Eschar);
        var hasThirdDegree = limb.Comp.Status.HasFlag(LimbStatusFlags.ThirdDegreeBurns);
        var hasDamagedOrgan = HasDamagedOrganInZone(target, limb.Comp.Zone);
        var hasDamagedEye = zone == BodyZone.Eyes && HasDamagedOrganKind(target, OrganKind.Eyes, false);
        var brainDamage = limb.Comp.Zone == BodyZone.Head ? GetDamagedOrganDamage(target, OrganKind.Brain, false) : 0f;
        var hasDamagedRoboticOrgan = HasDamagedRoboticOrganInZone(target, limb.Comp.Zone);
        var hasLarva = limb.Comp.Zone == BodyZone.Chest && HasComp<VictimInfectedComponent>(target);

        switch (tool)
        {
            case SurgeryToolKind.Scalpel:
                if (!open && !isRobot && !isDestroyed && zone != BodyZone.Eyes)
                    Add(output, SurgeryStepId.OpenIncision, Loc.GetString("st-surgery-step-open-incision-name"), Loc.GetString("st-surgery-step-open-incision-desc"));
                if (open && !retracted)
                    Add(output, SurgeryStepId.RetractSkin, Loc.GetString("st-surgery-step-retract-skin-name"), Loc.GetString("st-surgery-step-retract-skin-desc"));
                if (open && retracted && !sawed && limb.Comp.Zone is BodyZone.Chest or BodyZone.Head or BodyZone.Groin)
                    Add(output, SurgeryStepId.SawBones, Loc.GetString("st-surgery-step-saw-bones-name"), Loc.GetString("st-surgery-step-saw-bones-desc"));
                if (open && retracted && !isDestroyed && amputationStage == 0 && limb.Comp.Zone is not (BodyZone.Chest or BodyZone.Groin))
                    Add(output, SurgeryStepId.CutMuscle, Loc.GetString("st-surgery-step-cut-muscle-name"), Loc.GetString("st-surgery-step-cut-muscle-desc"));
                if (!isDestroyed && amputationStage == 1 && limb.Comp.Zone is not (BodyZone.Chest or BodyZone.Groin))
                    Add(output, SurgeryStepId.AmputateLimb, Loc.GetString("st-surgery-step-amputate-name"), Loc.GetString("st-surgery-step-amputate-desc"));
                if (hasEschar && !open)
                    Add(output, SurgeryStepId.DebrideEschar, Loc.GetString("st-surgery-step-debride-eschar-name"), Loc.GetString("st-surgery-step-debride-eschar-desc"));
                if (isDestroyed && !isAmputated && stumpStage == 0 && !headReattaching)
                    Add(output, SurgeryStepId.PrepareStump, Loc.GetString("st-surgery-step-prepare-stump-name"), Loc.GetString("st-surgery-step-prepare-stump-desc"));
                if (hasDamagedEye && corneaStage == 0)
                    Add(output, SurgeryStepId.SeparateCorneas, Loc.GetString("st-surgery-step-separate-corneas-name"), Loc.GetString("st-surgery-step-separate-corneas-desc"));
                break;

            case SurgeryToolKind.Hemostat:
                if (open && !clamped)
                    Add(output, SurgeryStepId.ClampBleeders, Loc.GetString("st-surgery-step-clamp-bleeders-name"), Loc.GetString("st-surgery-step-clamp-bleeders-desc"));
                if (open && !retracted)
                    Add(output, SurgeryStepId.RetractSkin, Loc.GetString("st-surgery-step-retract-skin-name"), Loc.GetString("st-surgery-step-retract-skin-desc"));
                if (open && clamped && retracted && hasIb)
                    Add(output, SurgeryStepId.FixInternalBleeding, Loc.GetString("st-surgery-step-fix-ib-name"), Loc.GetString("st-surgery-step-fix-ib-desc"));
                if (open && retracted && hasEmbedded)
                    Add(output, SurgeryStepId.RemoveShrapnel, Loc.GetString("st-surgery-step-remove-shrapnel-name"), Loc.GetString("st-surgery-step-remove-shrapnel-desc"));
                if (hasCavityItem)
                    Add(output, SurgeryStepId.RemoveCavityItem, Loc.GetString("st-surgery-step-remove-cavity-name"), Loc.GetString("st-surgery-step-remove-cavity-desc"));
                if (open && retracted && cavityOpen && hasLarva)
                    Add(output, SurgeryStepId.RemoveLarva, Loc.GetString("st-surgery-step-remove-larva-name"), Loc.GetString("st-surgery-step-remove-larva-desc"));
                if (open && retracted && hasDamagedOrgan && (!sawed || cavityOpen))
                    Add(output, SurgeryStepId.FixOrgan, Loc.GetString("st-surgery-step-fix-organ-name"), Loc.GetString("st-surgery-step-fix-organ-desc"));
                if (limb.Comp.Zone == BodyZone.Head && open && retracted && cavityOpen && brainDamage > 20f)
                    Add(output, SurgeryStepId.TreatHematoma, Loc.GetString("st-surgery-step-treat-hematoma-name"), Loc.GetString("st-surgery-step-treat-hematoma-desc"));
                if (limb.Comp.Zone == BodyZone.Head && open && retracted && cavityOpen && brainDamage is > 0f and <= 20f)
                    Add(output, SurgeryStepId.RemoveBoneChips, Loc.GetString("st-surgery-step-remove-bonechips-name"), Loc.GetString("st-surgery-step-remove-bonechips-desc"));
                if (hasDamagedEye && corneaStage == 1)
                    Add(output, SurgeryStepId.LiftCorneas, Loc.GetString("st-surgery-step-lift-corneas-name"), Loc.GetString("st-surgery-step-lift-corneas-desc"));
                if (hasDamagedEye && corneaStage == 3)
                    Add(output, SurgeryStepId.MendEyes, Loc.GetString("st-surgery-step-mend-eyes-name"), Loc.GetString("st-surgery-step-mend-eyes-desc"));
                if (headReattaching && !headConnectionsMended)
                    Add(output, SurgeryStepId.MendHeadConnections, Loc.GetString("st-surgery-step-mend-head-name"), Loc.GetString("st-surgery-step-mend-head-desc"));
                if (isDestroyed && !isAmputated && stumpStage == 1)
                    Add(output, SurgeryStepId.CloseStumpVeins, Loc.GetString("st-surgery-step-close-stump-veins-name"), Loc.GetString("st-surgery-step-close-stump-veins-desc"));
                if (isRobot && limb.Comp.Status.HasFlag(LimbStatusFlags.UncalibratedProsthetic))
                {
                    if (prostheticStage <= 1)
                        Add(output, SurgeryStepId.TightenProsthetic, Loc.GetString("st-surgery-step-tighten-prosthetic-name"), Loc.GetString("st-surgery-step-tighten-prosthetic-desc"));
                    else
                        Add(output, SurgeryStepId.CalibrateProsthetic, Loc.GetString("st-surgery-step-calibrate-prosthetic-name"), Loc.GetString("st-surgery-step-calibrate-prosthetic-desc"));
                }
                break;

            case SurgeryToolKind.Retractor:
                if (open && !retracted)
                    Add(output, SurgeryStepId.RetractSkin, Loc.GetString("st-surgery-step-retract-skin-name"), Loc.GetString("st-surgery-step-retract-skin-desc"));
                if (open && retracted && sawed && !cavityOpen)
                    Add(output, SurgeryStepId.PryRibcage, Loc.GetString("st-surgery-step-pry-ribcage-name"), Loc.GetString("st-surgery-step-pry-ribcage-desc"));
                if (open && retracted && cavityOpen && !cavityCreated)
                    Add(output, SurgeryStepId.CloseRibcage, Loc.GetString("st-surgery-step-close-ribcage-name"), Loc.GetString("st-surgery-step-close-ribcage-desc"));
                if (limb.Comp.Zone == BodyZone.Head && isDestroyed && !stumpPrepared && !headReattaching)
                    Add(output, SurgeryStepId.PrepareStump, Loc.GetString("st-surgery-step-prepare-stump-name"), Loc.GetString("st-surgery-step-prepare-stump-desc"));
                if (hasDamagedEye && corneaStage == 2)
                    Add(output, SurgeryStepId.OpenEyes, Loc.GetString("st-surgery-step-open-eyes-name"), Loc.GetString("st-surgery-step-open-eyes-desc"));
                break;

            case SurgeryToolKind.BoneSaw:
                if (open && retracted && !sawed && limb.Comp.Zone is BodyZone.Chest or BodyZone.Head or BodyZone.Groin)
                    Add(output, SurgeryStepId.SawBones, Loc.GetString("st-surgery-step-saw-bones-name"), Loc.GetString("st-surgery-step-saw-bones-desc"));
                if (!isDestroyed && amputationStage == 1 && limb.Comp.Zone is not (BodyZone.Chest or BodyZone.Groin))
                    Add(output, SurgeryStepId.AmputateLimb, Loc.GetString("st-surgery-step-amputate-name"), Loc.GetString("st-surgery-step-amputate-desc"));
                break;

            case SurgeryToolKind.BoneSetter:
                if (open && retracted && isBroken && bonePrepared)
                    Add(output, SurgeryStepId.SetBones, Loc.GetString("st-surgery-step-set-bones-name"), Loc.GetString("st-surgery-step-set-bones-desc"));
                if (isRobot && limb.Comp.Status.HasFlag(LimbStatusFlags.UncalibratedProsthetic) && prostheticStage >= 2)
                    Add(output, SurgeryStepId.CalibrateProsthetic, Loc.GetString("st-surgery-step-calibrate-prosthetic-name"), Loc.GetString("st-surgery-step-calibrate-prosthetic-desc"));
                break;

            case SurgeryToolKind.BoneGel:
                if (open && retracted && isBroken && !bonePrepared)
                    Add(output, SurgeryStepId.MendBones, Loc.GetString("st-surgery-step-mend-bones-name"), Loc.GetString("st-surgery-step-mend-bones-desc"));
                if (open && retracted && sawed && !cavityOpen)
                    Add(output, SurgeryStepId.CloseRibcage, Loc.GetString("st-surgery-step-seal-ribcage-name"), Loc.GetString("st-surgery-step-seal-ribcage-desc"));
                if (open && retracted && hasDamagedOrgan && (!sawed || cavityOpen))
                    Add(output, SurgeryStepId.FixOrgan, Loc.GetString("st-surgery-step-fix-organ-name"), Loc.GetString("st-surgery-step-fix-organ-desc"));
                if (hasThirdDegree && !hasEschar && !open)
                    Add(output, SurgeryStepId.GraftBurns, Loc.GetString("st-surgery-step-graft-burns-name"), Loc.GetString("st-surgery-step-graft-burns-desc"));
                break;

            case SurgeryToolKind.Cautery:
                if (cavityCreated)
                    Add(output, SurgeryStepId.CloseCavity, Loc.GetString("st-surgery-step-close-cavity-name"), Loc.GetString("st-surgery-step-close-cavity-desc"));
                if (hasDamagedEye && corneaStage == 4)
                    Add(output, SurgeryStepId.CloseEyes, Loc.GetString("st-surgery-step-close-eyes-name"), Loc.GetString("st-surgery-step-close-eyes-desc"));
                if (headReattaching && headConnectionsMended)
                    Add(output, SurgeryStepId.CloseHeadReattach, Loc.GetString("st-surgery-step-close-head-name"), Loc.GetString("st-surgery-step-close-head-desc"));
                if (open && !cavityCreated)
                    Add(output, SurgeryStepId.CauterizeIncision, Loc.GetString("st-surgery-step-cauterize-name"), Loc.GetString("st-surgery-step-cauterize-desc"));
                if (open && hasIb)
                    Add(output, SurgeryStepId.FixInternalBleeding, Loc.GetString("st-surgery-step-cauterize-ib-name"), Loc.GetString("st-surgery-step-cauterize-ib-desc"));
                if (open && retracted && hasDamagedRoboticOrgan && ((limb.Comp.Zone == BodyZone.Chest && cavityOpen) || limb.Comp.Zone == BodyZone.Groin))
                    Add(output, SurgeryStepId.RepairRoboticOrgan, Loc.GetString("st-surgery-step-repair-robotic-organ-name"), Loc.GetString("st-surgery-step-repair-robotic-organ-desc"));
                if (isRobot && (limb.Comp.Brute > FixedPoint2.Zero || limb.Comp.Burn > FixedPoint2.Zero))
                    Add(output, SurgeryStepId.RepairProsthetic, Loc.GetString("st-surgery-step-repair-prosthetic-name"), Loc.GetString("st-surgery-step-repair-prosthetic-desc"));
                if (isDestroyed && !isAmputated && stumpStage == 2)
                    Add(output, SurgeryStepId.CloseStump, Loc.GetString("st-surgery-step-close-stump-name"), Loc.GetString("st-surgery-step-close-stump-desc"));
                break;

            case SurgeryToolKind.SurgicalDrill:
                if (open && retracted && !cavityCreated &&
                    ((limb.Comp.Zone is BodyZone.Chest or BodyZone.Head && cavityOpen) || limb.Comp.Zone == BodyZone.Groin))
                {
                    Add(output, SurgeryStepId.CreateCavity, Loc.GetString("st-surgery-step-create-cavity-name"), Loc.GetString("st-surgery-step-create-cavity-desc"));
                }
                if (open && retracted && hasEmbedded)
                    Add(output, SurgeryStepId.RemoveShrapnel, Loc.GetString("st-surgery-step-drill-shrapnel-name"), Loc.GetString("st-surgery-step-drill-shrapnel-desc"));
                if (isRobot && limb.Comp.Status.HasFlag(LimbStatusFlags.UncalibratedProsthetic) && prostheticStage >= 2)
                    Add(output, SurgeryStepId.CalibrateProsthetic, Loc.GetString("st-surgery-step-calibrate-prosthetic-name"), Loc.GetString("st-surgery-step-calibrate-prosthetic-desc"));
                break;

            case SurgeryToolKind.Gauze:
                if (open && retracted && hasDamagedOrgan && (!sawed || cavityOpen))
                    Add(output, SurgeryStepId.FixOrgan, Loc.GetString("st-surgery-step-fix-organ-name"), Loc.GetString("st-surgery-step-fix-organ-desc"));
                break;

            case SurgeryToolKind.Ointment:
                if (hasThirdDegree && !hasEschar && !open)
                    Add(output, SurgeryStepId.GraftBurns, Loc.GetString("st-surgery-step-graft-burns-name"), Loc.GetString("st-surgery-step-graft-burns-desc"));
                break;

            case SurgeryToolKind.Suture:
                if (open && retracted && hasIb)
                    Add(output, SurgeryStepId.FixInternalBleeding, Loc.GetString("st-surgery-step-fix-ib-name"), Loc.GetString("st-surgery-step-fix-ib-desc"));
                if (limb.Comp.Zone == BodyZone.Head && open && retracted && cavityOpen && brainDamage > 20f)
                    Add(output, SurgeryStepId.TreatHematoma, Loc.GetString("st-surgery-step-treat-hematoma-name"), Loc.GetString("st-surgery-step-treat-hematoma-desc"));
                if (hasDamagedEye && corneaStage == 3)
                    Add(output, SurgeryStepId.MendEyes, Loc.GetString("st-surgery-step-mend-eyes-name"), Loc.GetString("st-surgery-step-mend-eyes-desc"));
                if (headReattaching && !headConnectionsMended)
                    Add(output, SurgeryStepId.MendHeadConnections, Loc.GetString("st-surgery-step-mend-head-name"), Loc.GetString("st-surgery-step-mend-head-desc"));
                if (isDestroyed && !isAmputated && stumpStage == 1)
                    Add(output, SurgeryStepId.CloseStumpVeins, Loc.GetString("st-surgery-step-close-stump-veins-name"), Loc.GetString("st-surgery-step-close-stump-veins-desc"));
                if (isDestroyed && !isAmputated && stumpStage == 2)
                    Add(output, SurgeryStepId.CloseStump, Loc.GetString("st-surgery-step-close-stump-name"), Loc.GetString("st-surgery-step-close-stump-desc"));
                if (open && !cavityCreated)
                    Add(output, SurgeryStepId.CloseIncision, Loc.GetString("st-surgery-step-cauterize-name"), Loc.GetString("st-surgery-step-cauterize-desc"));
                break;
        }
    }

    private static void Add(List<SurgeryStepOption> list, SurgeryStepId id, string name, string desc)
    {
        list.Add(new SurgeryStepOption(id, name, desc));
    }

    private bool HasDamagedOrganInZone(EntityUid target, BodyZone zone)
    {
        var physicalZone = BodyZoneHelper.ToPhysicalZone(zone);
        foreach (var (organId, _) in _body.GetBodyOrgans(target))
        {
            if (TryComp<OrganDamageComponent>(organId, out var organ) &&
                !organ.Robot &&
                organ.Kind is not (OrganKind.Eyes or OrganKind.Brain) &&
                BodyZoneHelper.ToPhysicalZone(organ.Zone) == physicalZone &&
                organ.Damage > 0f)
            {
                return true;
            }
        }

        return false;
    }

    private bool HasDamagedOrganKind(EntityUid target, OrganKind kind, bool robotic)
    {
        foreach (var (organId, _) in _body.GetBodyOrgans(target))
        {
            if (TryComp<OrganDamageComponent>(organId, out var organ) &&
                organ.Kind == kind &&
                organ.Robot == robotic &&
                organ.Damage > 0f)
            {
                return true;
            }
        }

        return false;
    }

    private float GetDamagedOrganDamage(EntityUid target, OrganKind kind, bool robotic)
    {
        var max = 0f;
        foreach (var (organId, _) in _body.GetBodyOrgans(target))
        {
            if (TryComp<OrganDamageComponent>(organId, out var organ) &&
                organ.Kind == kind &&
                organ.Robot == robotic &&
                organ.Damage > max)
            {
                max = organ.Damage;
            }
        }

        return max;
    }

    private bool HasDamagedRoboticOrganInZone(EntityUid target, BodyZone zone)
    {
        var physicalZone = BodyZoneHelper.ToPhysicalZone(zone);
        foreach (var (organId, _) in _body.GetBodyOrgans(target))
        {
            if (TryComp<OrganDamageComponent>(organId, out var organ) &&
                organ.Robot &&
                BodyZoneHelper.ToPhysicalZone(organ.Zone) == physicalZone &&
                organ.Damage > 0f)
            {
                return true;
            }
        }

        return false;
    }

    private void ExecuteReattachHead(EntityUid user, EntityUid target, Entity<LimbDamageComponent> limb, EntityUid headItem)
    {
        var state = EnsureComp<LimbSurgeryStateComponent>(limb);
        limb.Comp.Status &= ~(LimbStatusFlags.Destroyed | LimbStatusFlags.Amputated | LimbStatusFlags.Broken);
        limb.Comp.Status |= LimbStatusFlags.Organic;
        limb.Comp.Brute = FixedPoint2.Zero;
        limb.Comp.Burn = FixedPoint2.Zero;
        Dirty(limb);

        _dismemberment.RestoreLimbLayers(target, BodyZone.Head);
        state.StumpPrepared = false;
        state.StumpStage = 0;
        state.HeadReattaching = true;
        state.HeadConnectionsMended = false;
        Dirty(limb.Owner, state);

        QueueDel(headItem);
        _popup.PopupEntity(Loc.GetString("st-surgery-done-reattach-head"), target, user, PopupType.Medium);
    }

    private void ExecutePlaceCavityItem(EntityUid user, EntityUid target, Entity<LimbDamageComponent> limb, EntityUid itemUid)
    {
        var slot = _container.EnsureContainer<ContainerSlot>(limb.Owner, "st_cavity");
        if (!_container.Insert(itemUid, slot))
            return;

        if (TryComp<ItemComponent>(itemUid, out var item) && item.Size != "Tiny")
        {
            _bleeding.AddInternalBleeding(target, limb, 40f);
            _bleeding.AddExternalBleeding(target, limb, 15f);
            _localizedDamage.ApplyLimbDamage(target, limb, FixedPoint2.New(5), FixedPoint2.Zero);
        }

        _popup.PopupEntity(Loc.GetString("st-surgery-done-place-cavity"), target, user, PopupType.Medium);
    }

    private void ExecuteStep(EntityUid user, EntityUid target, Entity<LimbDamageComponent> limb, SurgeryStepId stepId, EntityUid tool)
    {
        var state = EnsureComp<LimbSurgeryStateComponent>(limb);

        switch (stepId)
        {
            case SurgeryStepId.OpenIncision:
                state.IncisionOpen = true;
                var toolProto = MetaData(tool).EntityPrototype?.ID;
                if (toolProto == "CMScalpelManager")
                {
                    state.BleedersClamped = true;
                    state.SkinRetracted = true;
                }
                else if (toolProto != null && toolProto.StartsWith("CMScalpelLaser", StringComparison.Ordinal))
                {
                    state.BleedersClamped = true;
                }
                _movementSpeed.RefreshMovementSpeedModifiers(target);
                _popup.PopupEntity(Loc.GetString("st-surgery-done-open-incision"), target, user);
                break;
            case SurgeryStepId.ClampBleeders:
                state.BleedersClamped = true;
                _popup.PopupEntity(Loc.GetString("st-surgery-done-clamp-bleeders"), target, user);
                break;
            case SurgeryStepId.RetractSkin:
                state.SkinRetracted = true;
                _movementSpeed.RefreshMovementSpeedModifiers(target);
                _popup.PopupEntity(Loc.GetString("st-surgery-done-retract-skin"), target, user);
                break;
            case SurgeryStepId.CloseIncision:
            case SurgeryStepId.CauterizeIncision:
                state.IncisionOpen = false;
                state.BleedersClamped = false;
                state.SkinRetracted = false;
                state.BonePrepared = false;
                state.BoneAligned = false;
                _movementSpeed.RefreshMovementSpeedModifiers(target);
                _popup.PopupEntity(Loc.GetString("st-surgery-done-close-incision"), target, user);
                break;
            case SurgeryStepId.FixInternalBleeding:
                _bleeding.StopInternalBleeding(limb.Owner);
                _popup.PopupEntity(Loc.GetString("st-surgery-done-fix-ib"), target, user, PopupType.Medium);
                break;
            case SurgeryStepId.MendBones:
                if (!_boneGel.TryUseGel(tool))
                {
                    _popup.PopupEntity(Loc.GetString("st-bonegel-empty"), target, user, PopupType.MediumCaution);
                    return;
                }
                state.BonePrepared = true;
                _popup.PopupEntity(Loc.GetString("st-surgery-done-mend-bones"), target, user);
                break;
            case SurgeryStepId.SetBones:
                if (!_boneGel.TryUseGel(tool))
                {
                    _popup.PopupEntity(Loc.GetString("st-bonegel-empty"), target, user, PopupType.MediumCaution);
                    return;
                }
                state.BonePrepared = false;
                state.BoneAligned = false;
                _fracture.RepairFracture(target, limb);
                _popup.PopupEntity(Loc.GetString("st-surgery-done-seal-bones"), target, user, PopupType.Medium);
                break;
            case SurgeryStepId.SawBones:
                state.BoneSawed = true;
                _popup.PopupEntity(Loc.GetString("st-surgery-done-saw-bones"), target, user);
                break;
            case SurgeryStepId.PryRibcage:
                state.CavityOpen = true;
                _popup.PopupEntity(Loc.GetString("st-surgery-done-pry-ribcage"), target, user);
                break;
            case SurgeryStepId.CloseRibcage:
                state.CavityOpen = false;
                state.BoneSawed = false;
                _popup.PopupEntity(Loc.GetString("st-surgery-done-close-ribcage"), target, user);
                break;
            case SurgeryStepId.FixOrgan:
                var physicalLimbZone = BodyZoneHelper.ToPhysicalZone(limb.Comp.Zone);
                foreach (var (organId, _) in _body.GetBodyOrgans(target))
                {
                    if (TryComp<OrganDamageComponent>(organId, out var organ) &&
                        !organ.Robot &&
                        organ.Kind is not (OrganKind.Eyes or OrganKind.Brain) &&
                        BodyZoneHelper.ToPhysicalZone(organ.Zone) == physicalLimbZone &&
                        organ.Damage > 0f)
                    {
                        _organs.RepairOrgan(target, (organId, organ), 30f);
                        break;
                    }
                }
                _popup.PopupEntity(Loc.GetString("st-surgery-done-fix-organ"), target, user, PopupType.Medium);
                break;
            case SurgeryStepId.TreatHematoma:
                foreach (var (organId, _) in _body.GetBodyOrgans(target))
                {
                    if (TryComp<OrganDamageComponent>(organId, out var organ) &&
                        organ.Kind == OrganKind.Brain &&
                        !organ.Robot &&
                        organ.Damage > 20f)
                    {
                        _organs.RepairOrgan(target, (organId, organ), organ.Damage - 20f);
                        break;
                    }
                }
                _popup.PopupEntity(Loc.GetString("st-surgery-done-treat-hematoma"), target, user, PopupType.Medium);
                break;
            case SurgeryStepId.RemoveBoneChips:
                foreach (var (organId, _) in _body.GetBodyOrgans(target))
                {
                    if (TryComp<OrganDamageComponent>(organId, out var organ) &&
                        organ.Kind == OrganKind.Brain &&
                        !organ.Robot &&
                        organ.Damage > 0f)
                    {
                        _organs.RepairOrgan(target, (organId, organ), organ.Damage);
                        break;
                    }
                }
                _popup.PopupEntity(Loc.GetString("st-surgery-done-remove-bonechips"), target, user, PopupType.Medium);
                break;
            case SurgeryStepId.SeparateCorneas:
                state.CorneaStage = 1;
                _popup.PopupEntity(Loc.GetString("st-surgery-done-separate-corneas"), target, user);
                break;
            case SurgeryStepId.LiftCorneas:
                state.CorneaStage = 2;
                _popup.PopupEntity(Loc.GetString("st-surgery-done-lift-corneas"), target, user);
                break;
            case SurgeryStepId.OpenEyes:
                state.CorneaStage = 3;
                _popup.PopupEntity(Loc.GetString("st-surgery-done-open-eyes"), target, user);
                break;
            case SurgeryStepId.MendEyes:
                state.CorneaStage = 4;
                _popup.PopupEntity(Loc.GetString("st-surgery-done-mend-eyes"), target, user);
                break;
            case SurgeryStepId.CloseEyes:
                state.CorneaStage = 0;
                foreach (var (organId, _) in _body.GetBodyOrgans(target))
                {
                    if (TryComp<OrganDamageComponent>(organId, out var organ) &&
                        organ.Kind == OrganKind.Eyes &&
                        !organ.Robot &&
                        organ.Damage > 0f)
                    {
                        _organs.RepairOrgan(target, (organId, organ), organ.Damage);
                    }
                }
                _popup.PopupEntity(Loc.GetString("st-surgery-done-close-eyes"), target, user, PopupType.Medium);
                break;
            case SurgeryStepId.RepairRoboticOrgan:
                var roboZone = BodyZoneHelper.ToPhysicalZone(limb.Comp.Zone);
                foreach (var (organId, _) in _body.GetBodyOrgans(target))
                {
                    if (TryComp<OrganDamageComponent>(organId, out var organ) &&
                        organ.Robot &&
                        BodyZoneHelper.ToPhysicalZone(organ.Zone) == roboZone &&
                        organ.Damage > 0f)
                    {
                        _organs.RepairOrgan(target, (organId, organ), organ.Damage);
                        break;
                    }
                }
                _popup.PopupEntity(Loc.GetString("st-surgery-done-repair-robotic-organ"), target, user, PopupType.Medium);
                break;
            case SurgeryStepId.CreateCavity:
                state.CavityCreated = true;
                _popup.PopupEntity(Loc.GetString("st-surgery-done-create-cavity"), target, user);
                break;
            case SurgeryStepId.RemoveCavityItem:
                if (_container.TryGetContainer(limb.Owner, "st_cavity", out var cavity))
                    _container.EmptyContainer(cavity, destination: Transform(target).Coordinates);
                _popup.PopupEntity(Loc.GetString("st-surgery-done-remove-cavity"), target, user, PopupType.Medium);
                break;
            case SurgeryStepId.CloseCavity:
                state.CavityCreated = false;
                _popup.PopupEntity(Loc.GetString("st-surgery-done-close-cavity"), target, user);
                break;
            case SurgeryStepId.MendHeadConnections:
                state.HeadConnectionsMended = true;
                _popup.PopupEntity(Loc.GetString("st-surgery-done-mend-head"), target, user);
                break;
            case SurgeryStepId.CloseHeadReattach:
                state.HeadReattaching = false;
                state.HeadConnectionsMended = false;
                RemComp<RMCDefibrillatorBlockedComponent>(target);
                RemComp<UnrevivableComponent>(target);
                _popup.PopupEntity(Loc.GetString("st-surgery-done-close-head"), target, user, PopupType.Large);
                break;
            case SurgeryStepId.CutMuscle:
                state.AmputationStage = 1;
                _popup.PopupEntity(Loc.GetString("st-surgery-done-cut-muscle"), target, user);
                break;
            case SurgeryStepId.CloseStumpVeins:
                state.StumpStage = 2;
                if (limb.Comp.ParentZone is { } pZone && _localizedBody.TryGetLimb(target, pZone, out var pLimb))
                    _bleeding.StopExternalBleeding(pLimb.Owner);
                _popup.PopupEntity(Loc.GetString("st-surgery-done-close-stump-veins"), target, user);
                break;
            case SurgeryStepId.CloseStump:
                state.StumpStage = 0;
                state.StumpPrepared = true;
                limb.Comp.Status |= LimbStatusFlags.Amputated;
                Dirty(limb);
                _popup.PopupEntity(Loc.GetString("st-surgery-done-close-stump"), target, user, PopupType.Medium);
                break;
            case SurgeryStepId.RemoveShrapnel:
                if (TryComp<EmbeddedObjectsComponent>(limb, out var emb) && emb.Items.Count > 0)
                    _embedded.RemoveEmbeddedClean(limb, emb.Items[0], target);
                _popup.PopupEntity(Loc.GetString("st-surgery-done-remove-shrapnel"), target, user, PopupType.Medium);
                break;
            case SurgeryStepId.DebrideEschar:
                _eschar.ClearEschar(limb);
                _popup.PopupEntity(Loc.GetString("st-surgery-done-debride-eschar"), target, user, PopupType.Medium);
                break;
            case SurgeryStepId.GraftBurns:
                _eschar.ClearThirdDegreeBurns(limb);
                _popup.PopupEntity(Loc.GetString("st-surgery-done-graft-burns"), target, user, PopupType.Medium);
                break;
            case SurgeryStepId.AmputateLimb:
                state.AmputationStage = 0;
                state.IncisionOpen = false;
                state.BleedersClamped = false;
                state.SkinRetracted = false;
                _dismemberment.DismemberLimb(target, limb, amputated: true);
                break;
            case SurgeryStepId.PrepareStump:
                state.StumpPrepared = true;
                state.StumpStage = 1;
                _popup.PopupEntity(Loc.GetString("st-surgery-done-prepare-stump"), target, user);
                break;
            case SurgeryStepId.TightenProsthetic:
                state.ProstheticStage = 2;
                Dirty(limb.Owner, state);
                _popup.PopupEntity(Loc.GetString("st-surgery-done-tighten-prosthetic"), target, user, PopupType.Medium);
                break;
            case SurgeryStepId.CalibrateProsthetic:
                ClearUncalibratedRecursive(target, limb);
                state.ProstheticStage = 0;
                Dirty(limb.Owner, state);
                _movementSpeed.RefreshMovementSpeedModifiers(target);
                _popup.PopupEntity(Loc.GetString("st-surgery-done-calibrate-prosthetic"), target, user, PopupType.Medium);
                break;
            case SurgeryStepId.RepairProsthetic:
                limb.Comp.Brute = FixedPoint2.Zero;
                limb.Comp.Burn = FixedPoint2.Zero;
                Dirty(limb);
                if (TryComp<LocalizedBodyComponent>(target, out var bodyComp) &&
                    TryComp<DamageableComponent>(target, out var damageable))
                {
                    _localizedDamage.SyncMobDamage((target, bodyComp), damageable);
                }
                _popup.PopupEntity(Loc.GetString("st-surgery-done-repair-prosthetic"), target, user, PopupType.Medium);
                break;
            case SurgeryStepId.RemoveLarva:
                RemComp<VictimInfectedComponent>(target);
                _popup.PopupEntity(Loc.GetString("st-surgery-done-remove-larva"), target, user, PopupType.Large);
                break;
        }

        _audio.PlayPvs(GetSuccessSound(stepId), target);

        if (state.IsClean)
            RemComp<LimbSurgeryStateComponent>(limb);
        else
            Dirty(limb.Owner, state);
    }

    private void ClearUncalibratedRecursive(EntityUid target, Entity<LimbDamageComponent> limb)
    {
        if (limb.Comp.Status.HasFlag(LimbStatusFlags.UncalibratedProsthetic))
        {
            limb.Comp.Status &= ~LimbStatusFlags.UncalibratedProsthetic;
            Dirty(limb);
        }

        foreach (var childZone in limb.Comp.ChildZones)
        {
            if (_localizedBody.TryGetLimb(target, childZone, out var childLimb))
                ClearUncalibratedRecursive(target, childLimb);
        }
    }
}
