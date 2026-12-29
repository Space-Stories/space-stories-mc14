using System.Text;
using Content.Shared._RMC14.Body;
using Content.Shared._RMC14.Hands;
using Content.Shared._RMC14.Marines.Skills;
using Content.Shared._RMC14.Mobs;
using Content.Shared._RMC14.Temperature;
using Content.Shared._Stories.Medical;
using Content.Shared._Stories.Medical.Bleeding;
using Content.Shared._Stories.Medical.Blood;
using Content.Shared._Stories.Medical.BodyZones;
using Content.Shared._Stories.Medical.Organs;
using Content.Shared._Stories.Medical.Pain;
using Content.Shared._Stories.Medical.Shrapnel;
using Content.Shared._Stories.Medical.Surgery;
using Content.Shared._Stories.Medical.Wounds;
using Content.Shared.Body.Systems;
using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Storage.Components;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.Timing;
using Content.Shared.UserInterface;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._RMC14.Medical.Scanner;

public sealed partial class HealthScannerSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private BleedingSystem _bleeding = default!; // Stories-NewMed
    [Dependency] private BloodTypeSystem _bloodType = default!; // Stories-NewMed
    [Dependency] private SharedBodySystem _body = default!; // Stories-NewMed
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedEntityStorageSystem _entityStorage = default!;
    [Dependency] private LimbWoundsSystem _limbWounds = default!; // Stories-NewMed
    [Dependency] private LocalizedBodySystem _localizedBody = default!; // Stories-NewMed
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedRMCBloodstreamSystem _rmcBloodstream = default!;
    [Dependency] private RMCHandsSystem _rmcHands = default!;
    [Dependency] private RMCPulseSystem _rmcPulse = default!;
    [Dependency] private SharedRMCTemperatureSystem _rmcTemperature = default!;
    [Dependency] private SkillsSystem _skills = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;
    [Dependency] private SharedInteractionSystem _interact = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<HealthScannerComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<HealthScannerComponent, DoAfterAttemptEvent<HealthScannerDoAfterEvent>>(OnDoAfterAttempt);
        SubscribeLocalEvent<HealthScannerComponent, HealthScannerDoAfterEvent>(OnDoAfter);
        SubscribeLocalEvent<HealthScannerComponent, ActivatableUIOpenAttemptEvent>(OnUIActivateAttempt);
    }

    private void OnAfterInteract(Entity<HealthScannerComponent> scanner, ref AfterInteractEvent args)
    {
        if (!args.CanReach ||
            args.Target is not { } target ||
            !CanUseHealthScannerPopup(scanner, args.User, ref target))
        {
            return;
        }

        var delay = _skills.GetDelay(args.User, scanner);
        var ev = new HealthScannerDoAfterEvent();
        var doAfter = new DoAfterArgs(EntityManager, args.User, delay, ev, scanner, target, scanner)
        {
            BreakOnMove = true,
            AttemptFrequency = AttemptFrequency.EveryTick
        };

        if (delay > TimeSpan.Zero)
        {
            var name = Loc.GetString("zzzz-the", ("ent", target));
            _popup.PopupClient($"You start fumbling around with {name}...", target, args.User);
        }

        _doAfter.TryStartDoAfter(doAfter);
    }

    private void OnUIActivateAttempt(Entity<HealthScannerComponent> scanner, ref ActivatableUIOpenAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        if (scanner.Comp.Target == null)
        {
            _popup.PopupClient(Loc.GetString("health-analyzer-window-no-patient-data-text"), scanner, args.User, PopupType.SmallCaution);

            args.Cancel();
        }
    }

    private void OnDoAfterAttempt(Entity<HealthScannerComponent> ent, ref DoAfterAttemptEvent<HealthScannerDoAfterEvent> args)
    {
        var doAfter = args.DoAfter.Args;
        if (doAfter.Target is not { } target)
            return;

        if (!CanUseHealthScannerPopup(ent, doAfter.User, ref target))
        {
            args.Cancel();
            return;
        }

        var userCoords = Transform(doAfter.User).Coordinates;
        if (!_transform.InRange(userCoords, args.DoAfter.UserPosition, doAfter.MovementThreshold))
            args.Cancel();
    }

    private void OnDoAfter(Entity<HealthScannerComponent> scanner, ref HealthScannerDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;

        args.Handled = true;

        if (TryComp(scanner, out UseDelayComponent? useDelay))
            _useDelay.TryResetDelay((scanner, useDelay));

        scanner.Comp.Target = target;
        Dirty(scanner);

        _audio.PlayPredicted(scanner.Comp.Sound, scanner, args.User);
        _ui.OpenUi(scanner.Owner, HealthScannerUIKey.Key, args.User);
        UpdateUI(scanner);
    }

    /// <param name="scanner">The Health Scanner</param>
    /// <param name="user"> The entity using the Health Scanner</param>
    /// <param name="target">The entity being scanned by the Health Scanner. May be changed</param>
    /// <returns></returns>
    private bool CanUseHealthScannerPopup(Entity<HealthScannerComponent> scanner, EntityUid user, ref EntityUid target)
    {
        SharedEntityStorageComponent? entityStorage = null;
        if (HasComp<HealthScannableContainerComponent>(target) && _entityStorage.ResolveStorage(target, ref entityStorage))
        {
            foreach (var entity in entityStorage.Contents.ContainedEntities)
            {
                if (HasComp<DamageableComponent>(entity) &&
                HasComp<MobStateComponent>(entity) &&
                HasComp<MobThresholdsComponent>(entity))
                {
                    target = entity;
                    break;
                }
            }
        }

        if (!HasComp<DamageableComponent>(target) ||
            !HasComp<MobStateComponent>(target) ||
            !HasComp<MobThresholdsComponent>(target))
        {
            _popup.PopupClient("You can't analyze that!", target, user);
            return false;
        }

        if (TryComp(scanner, out UseDelayComponent? useDelay) &&
            _useDelay.IsDelayed((scanner, useDelay)))
        {
            return false;
        }

        var ev = new HealthScannerAttemptTargetEvent();
        RaiseLocalEvent(target, ref ev);
        if (ev.Cancelled)
        {
            if (ev.Popup != null)
                _popup.PopupClient(ev.Popup, target, user);

            return false;
        }

        return true;
    }

    private void UpdateUI(Entity<HealthScannerComponent> scanner)
    {
        if (scanner.Comp.Target is not { } target)
            return;

        if (TerminatingOrDeleted(target))
        {
            if (!TerminatingOrDeleted(scanner))
                _ui.CloseUi(scanner.Owner, HealthScannerUIKey.Key);

            scanner.Comp.Target = null;
            Dirty(scanner);
            return;
        }

        if (!_rmcHands.TryGetHolder(scanner, out var user) || !_interact.InRangeUnobstructed(user, scanner.Comp.Target.Value))
            return;

        var state = GetScanState(target, scanner.Comp.DetailLevel);
        _ui.SetUiState(scanner.Owner, HealthScannerUIKey.Key, new HealthScannerBuiState(state));
    }

    public HealthScanState GetScanState(EntityUid target, HealthScanDetailLevel detailLevel)
    {
        var blood = FixedPoint2.Zero;
        var maxBlood = FixedPoint2.Zero;
        if (_rmcBloodstream.TryGetBloodSolution(target, out var bloodstream))
        {
            blood = bloodstream.Volume;
            maxBlood = bloodstream.MaxVolume;
        }

        _rmcBloodstream.TryGetChemicalSolution(target, out _, out var chemicals);
        _rmcTemperature.TryGetCurrentTemperature(target, out var temperature);

        var pulse = _rmcPulse.TryGetPulseReading(target, true, out _);
        var bleeding = _rmcBloodstream.IsBleeding(target) || _bleeding.IsBleeding(target); // Stories-NewMed
        var damage = TryComp<DamageableComponent>(target, out var dam) ? dam.Damage : new();
        // Stories-NewMed-Start
        var hasUntreatedBrute = _limbWounds.HasUntreated(target, WoundType.Brute);
        var hasUntreatedBurn = _limbWounds.HasUntreated(target, WoundType.Burn);
        // Stories-NewMed-End
        var mobState = TryComp<MobStateComponent>(target, out var mob) ? mob.CurrentState : MobState.Alive;

        // Stories-NewMed-Start
        string? bloodType = null;
        string? painLevel = null;
        var inPainCrit = false;
        var heartBroken = false;
        var lungRuptured = false;
        List<HealthScanLimbEntry>? limbEntries = null;
        List<HealthScanOrganEntry>? organEntries = null;

        if (HasComp<LocalizedBodyComponent>(target))
        {
            if (TryComp<BloodTypeComponent>(target, out var bloodComp))
                bloodType = _bloodType.FormatBloodType(bloodComp.BloodType);

            if (TryComp<PainComponent>(target, out var painComp) && painComp.FeelsPain)
            {
                inPainCrit = mobState == MobState.Alive && painComp.InPainCrit;
                if (TryComp<MedicalStatusComponent>(target, out var medStatus) &&
                    medStatus.HasChemEffect(ChemEffectFlags.NoPain | ChemEffectFlags.Oxycodone))
                {
                    painLevel = "Numb";
                }
                else
                {
                    painLevel = painComp.Level.ToString();
                }
            }

            var limbs = new List<Entity<LimbDamageComponent>>();
            _localizedBody.GetLimbs(target, limbs);
            foreach (var limb in limbs)
            {
                var l = limb.Comp;
                var hasIb = TryComp<LimbBleedingComponent>(limb, out var bleed) && bleed.InternalLoss > 0f;
                var hasExt = bleed != null && bleed.ExternalLoss > 0f;
                var embCount = TryComp<EmbeddedObjectsComponent>(limb, out var emb) ? emb.Items.Count : 0;
                var isBroken = (l.Status & LimbStatusFlags.Broken) != 0;
                var isSplinted = (l.Status & LimbStatusFlags.Splinted) != 0;
                var isThirdDegree = (l.Status & LimbStatusFlags.ThirdDegreeBurns) != 0;
                var isEschar = (l.Status & LimbStatusFlags.Eschar) != 0;
                var isMissing = (l.Status & (LimbStatusFlags.Destroyed | LimbStatusFlags.Amputated)) != 0;
                var isRobot = (l.Status & LimbStatusFlags.Robot) != 0;
                var isUncalibrated = (l.Status & LimbStatusFlags.UncalibratedProsthetic) != 0;
                var openIncision = TryComp<LimbSurgeryStateComponent>(limb, out var surg) && surg.IncisionOpen;

                if (l.Brute <= FixedPoint2.Zero &&
                    l.Burn <= FixedPoint2.Zero &&
                    !hasIb &&
                    !hasExt &&
                    embCount == 0 &&
                    !isBroken &&
                    !isSplinted &&
                    !isThirdDegree &&
                    !isEschar &&
                    !isMissing &&
                    !isUncalibrated &&
                    !openIncision)
                {
                    continue;
                }

                var hasBruteWound = false;
                var allBruteBandaged = true;
                var hasBurnWound = false;
                var allBurnSalved = true;

                if (TryComp<LimbWoundsComponent>(limb, out var wounds))
                {
                    foreach (var w in wounds.Wounds)
                    {
                        if (w.Kind is WoundKind.Cut or WoundKind.Bruise)
                        {
                            hasBruteWound = true;
                            if (!w.Treated)
                                allBruteBandaged = false;
                        }
                        else if (w.Kind == WoundKind.Burn)
                        {
                            hasBurnWound = true;
                            if (!w.Treated)
                                allBurnSalved = false;
                        }
                    }
                }

                var bandaged = hasBruteWound && allBruteBandaged;
                var salved = hasBurnWound && allBurnSalved;

                limbEntries ??= new List<HealthScanLimbEntry>();
                limbEntries.Add(new HealthScanLimbEntry(
                    FormatZoneName(l.Zone),
                    l.Brute,
                    l.Burn,
                    bandaged,
                    salved,
                    isMissing,
                    hasExt,
                    hasIb,
                    isBroken,
                    isSplinted,
                    isThirdDegree,
                    isEschar,
                    isRobot,
                    isUncalibrated,
                    openIncision,
                    embCount));
            }

            foreach (var (organId, _) in _body.GetBodyOrgans(target))
            {
                if (!TryComp<OrganDamageComponent>(organId, out var organ) || organ.Status == OrganStatus.Healthy)
                    continue;

                if (organ.Kind == OrganKind.Heart && organ.Status >= OrganStatus.Broken)
                    heartBroken = true;
                if (organ.Kind == OrganKind.Lungs && organ.Status >= OrganStatus.Broken)
                    lungRuptured = true;

                organEntries ??= new List<HealthScanOrganEntry>();
                organEntries.Add(new HealthScanOrganEntry(
                    organ.Kind.ToString(),
                    organ.Damage,
                    organ.Status.ToString(),
                    organ.Robot));
            }
        }

        return new HealthScanState(
            GetNetEntity(target),
            mobState,
            damage,
            hasUntreatedBrute,
            hasUntreatedBurn,
            blood,
            maxBlood,
            temperature,
            pulse,
            chemicals,
            bleeding,
            detailLevel,
            _net.IsClient, // TODO RMC14 predict temperature
            bloodType,
            painLevel,
            inPainCrit,
            heartBroken,
            lungRuptured,
            limbEntries,
            organEntries
        );
    }

    private static string FormatZoneName(BodyZone zone)
    {
        return zone switch
        {
            BodyZone.Chest => "Chest",
            BodyZone.Groin => "Groin",
            BodyZone.Head => "Head",
            BodyZone.Eyes => "Eyes",
            BodyZone.Mouth => "Mouth",
            BodyZone.LeftArm => "LeftArm",
            BodyZone.RightArm => "RightArm",
            BodyZone.LeftHand => "LeftHand",
            BodyZone.RightHand => "RightHand",
            BodyZone.LeftLeg => "LeftLeg",
            BodyZone.RightLeg => "RightLeg",
            BodyZone.LeftFoot => "LeftFoot",
            BodyZone.RightFoot => "RightFoot",
            _ => "Chest",
        };
    }
    // Stories-NewMed-End

    public override void Update(float frameTime)
    {
        if (_net.IsClient)
            return;

        var time = _timing.CurTime;
        var scanners = EntityQueryEnumerator<HealthScannerComponent>();
        while (scanners.MoveNext(out var uid, out var active))
        {
            if (time < active.UpdateAt)
                continue;

            active.UpdateAt = time + active.UpdateCooldown;

            //Only update the UI if delay would be zero and its in our hands
            if (_rmcHands.TryGetHolder(uid, out var user) && _skills.GetDelay(user, uid) <= TimeSpan.Zero)
                UpdateUI((uid, active));
        }
    }
}
