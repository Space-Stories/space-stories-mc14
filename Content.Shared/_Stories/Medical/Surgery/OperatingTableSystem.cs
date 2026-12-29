using Content.Shared._RMC14.Medical.Surgery;
using Content.Shared._Stories.Medical.Blood;
using Content.Shared._Stories.Medical.BodyZones;
using Content.Shared.Bed.Sleep;
using Content.Shared.Body.Systems;
using Content.Shared.Buckle.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Examine;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Shared._Stories.Medical.Surgery;

public sealed partial class OperatingTableSystem : EntitySystem
{
    private const byte ExamFlagNotAwake = 1;
    private const byte ExamFlagLowBlood = 2;
    private static readonly TimeSpan ProcessInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan PopupThrottle = TimeSpan.FromSeconds(2.5);
    private static readonly TimeSpan AnesthesiaDuration = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan WakeDelay = TimeSpan.FromSeconds(5);

    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedBloodstreamSystem _bloodstream = default!;
    [Dependency] private BloodTypeSystem _bloodType = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private LocalizedBodySystem _localizedBody = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SleepingSystem _sleeping = default!;
    [Dependency] private SharedStatusEffectsSystem _statusEffects = default!;
    [Dependency] private IGameTiming _timing = default!;

    private TimeSpan _nextProcessTime;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CMOperatingTableComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<CMOperatingTableComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<CMOperatingTableComponent, StrapAttemptEvent>(OnStrapAttempt);
        SubscribeLocalEvent<LocalizedBodyComponent, BuckledEvent>(OnPatientBuckled);
        SubscribeLocalEvent<LocalizedBodyComponent, UnbuckledEvent>(OnPatientUnbuckled);
        SubscribeNetworkEvent<ConfirmOptableAnesthesiaEvent>(OnConfirmAnesthesia);
    }

    private void OnMapInit(Entity<CMOperatingTableComponent> ent, ref MapInitEvent args)
    {
        if (!_net.IsServer)
            return;

        _appearance.SetData(ent.Owner, OperatingTableVisuals.State, OperatingTableState.Idle);
    }

    private void OnExamined(Entity<CMOperatingTableComponent> ent, ref ExaminedEvent args)
    {
        if (TryGetTank(ent, out var tank))
            args.PushMarkup(Loc.GetString("st-optable-examine-tank", ("pressure", $"{tank.Comp.Pressure:F1}")));
        else
            args.PushMarkup(Loc.GetString("st-optable-examine-no-tank"));
    }

    private void OnStrapAttempt(Entity<CMOperatingTableComponent> ent, ref StrapAttemptEvent args)
    {
        if (!_net.IsServer)
            return;

        ent.Comp.SelfBucklePatient = null;
        if (args.User == args.Buckle.Owner)
            ent.Comp.SelfBucklePatient = args.Buckle.Owner;
    }

    private void OnPatientBuckled(Entity<LocalizedBodyComponent> ent, ref BuckledEvent args)
    {
        if (!_net.IsServer || !TryComp<CMOperatingTableComponent>(args.Strap, out var table))
            return;

        if (_localizedBody.TryGetLimb(ent.Owner, BodyZone.Head, out var head) &&
            (head.Comp.Status & (LimbStatusFlags.Destroyed | LimbStatusFlags.Amputated)) != 0)
        {
            table.SelfBucklePatient = null;
            _appearance.SetData(args.Strap, OperatingTableVisuals.State, OperatingTableState.Idle);
            return;
        }

        if (!TryGetTank((args.Strap, table), out var tank) || tank.Comp.Pressure <= 0f)
        {
            table.SelfBucklePatient = null;
            ShowThrottledPopup(args.Strap, table, Loc.GetString("st-optable-no-tank"), PopupType.MediumCaution);
            _appearance.SetData(args.Strap, OperatingTableVisuals.State, OperatingTableState.Idle);
            return;
        }

        if (table.SelfBucklePatient == ent.Owner)
        {
            table.SelfBucklePatient = null;
            if (TryComp<ActorComponent>(ent.Owner, out var actor))
            {
                RaiseNetworkEvent(new OpenOptableAnesthesiaConfirmEvent(GetNetEntity(args.Strap)), actor.PlayerSession);
                return;
            }
        }

        table.SelfBucklePatient = null;
        ApplyAnesthesia(args.Strap, table, ent.Owner);
    }

    private void OnConfirmAnesthesia(ConfirmOptableAnesthesiaEvent msg, EntitySessionEventArgs args)
    {
        if (!_net.IsServer || args.SenderSession.AttachedEntity is not { } patient)
            return;

        if (!TryGetEntity(msg.Table, out var tableUid) ||
            !TryComp<CMOperatingTableComponent>(tableUid, out var table) ||
            !TryComp<BuckleComponent>(patient, out var buckle))
        {
            return;
        }

        if (!msg.Accept || buckle.BuckledTo != tableUid)
            return;

        if (!TryGetTank((tableUid.Value, table), out var tank) || tank.Comp.Pressure <= 0f)
        {
            ShowThrottledPopup(tableUid.Value, table, Loc.GetString("st-optable-no-tank"), PopupType.MediumCaution);
            return;
        }

        ApplyAnesthesia(tableUid.Value, table, patient);
    }

    private void ApplyAnesthesia(EntityUid tableUid, CMOperatingTableComponent table, EntityUid patient)
    {
        if (_inventory.TryGetSlotEntity(patient, "mask", out var oldMask) &&
            !HasComp<OptableMaskComponent>(oldMask))
        {
            _inventory.TryUnequip(patient, "mask", silent: true, force: true);
        }

        if (!_inventory.TryGetSlotEntity(patient, "mask", out _))
        {
            var mask = Spawn(table.MaskProto, Transform(patient).Coordinates);
            EnsureComp<OptableMaskComponent>(mask);
            _inventory.TryEquip(patient, mask, "mask", silent: true, force: true);
        }

        _statusEffects.TrySetStatusEffectDuration(patient, SleepingSystem.StatusEffectForcedSleeping, AnesthesiaDuration);
        _sleeping.TrySleeping(patient);
        table.NextPopupTime = _timing.CurTime + PopupThrottle;
        _popup.PopupEntity(Loc.GetString("st-surgery-optable-anesthesia"), patient, patient, PopupType.Medium);

        var state = _mobState.IsDead(patient) ? OperatingTableState.Idle : OperatingTableState.Active;
        _appearance.SetData(tableUid, OperatingTableVisuals.State, state);
    }

    private void OnPatientUnbuckled(Entity<LocalizedBodyComponent> ent, ref UnbuckledEvent args)
    {
        if (!_net.IsServer || !TryComp<CMOperatingTableComponent>(args.Strap, out var table))
            return;

        table.SelfBucklePatient = null;

        var hadMask = false;
        if (_inventory.TryGetSlotEntity(ent.Owner, "mask", out var mask) &&
            HasComp<OptableMaskComponent>(mask))
        {
            hadMask = true;
            _inventory.TryUnequip(ent.Owner, "mask", silent: true, force: true);
            QueueDel(mask);
            _statusEffects.TrySetStatusEffectDuration(ent.Owner, SleepingSystem.StatusEffectForcedSleeping, WakeDelay);
        }

        table.PatientExamFlags = 0;
        _appearance.SetData(args.Strap, OperatingTableVisuals.State, OperatingTableState.Idle);
        if (hadMask)
            ShowThrottledPopup(ent.Owner, table, Loc.GetString("st-optable-unbuckle"), PopupType.Small);
    }

    private void ShowThrottledPopup(EntityUid uid, CMOperatingTableComponent table, string message, PopupType type)
    {
        var curTime = _timing.CurTime;
        if (curTime < table.NextPopupTime)
            return;

        table.NextPopupTime = curTime + PopupThrottle;
        _popup.PopupEntity(message, uid, type);
    }

    private bool TryGetTank(Entity<CMOperatingTableComponent> table, out Entity<AnestheticTankComponent> tank)
    {
        tank = default;
        if (_itemSlots.GetItemOrNull(table.Owner, table.Comp.TankContainerId) is not { } tankUid ||
            !TryComp<AnestheticTankComponent>(tankUid, out var tankComp))
        {
            return false;
        }

        tank = (tankUid, tankComp);
        return true;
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

        var query = EntityQueryEnumerator<CMOperatingTableComponent, StrapComponent>();
        while (query.MoveNext(out var uid, out var table, out var strap))
        {
            if (strap.BuckledEntities.Count == 0)
            {
                if (table.PatientExamFlags != 0)
                {
                    table.PatientExamFlags = 0;
                    _appearance.SetData(uid, OperatingTableVisuals.State, OperatingTableState.Idle);
                }
                continue;
            }

            foreach (var patient in strap.BuckledEntities)
            {
                var isDead = _mobState.IsDead(patient);
                var hasMask = _inventory.TryGetSlotEntity(patient, "mask", out var mask) &&
                              HasComp<OptableMaskComponent>(mask);
                _appearance.SetData(uid, OperatingTableVisuals.State, isDead || !hasMask ? OperatingTableState.Idle : OperatingTableState.Active);

                var warned = false;
                if (hasMask && TryGetTank((uid, table), out var tank) && tank.Comp.Pressure > 0f)
                {
                    tank.Comp.Pressure = Math.Max(0f, tank.Comp.Pressure - 1.5f);
                    Dirty(tank);
                    if (tank.Comp.Pressure <= 0f)
                    {
                        _statusEffects.TrySetStatusEffectDuration(patient, SleepingSystem.StatusEffectForcedSleeping, WakeDelay);
                        if (curTime >= table.NextPopupTime)
                        {
                            table.NextPopupTime = curTime + PopupThrottle;
                            _popup.PopupEntity(Loc.GetString("st-optable-tank-empty"), uid, PopupType.MediumCaution);
                            warned = true;
                        }
                    }
                    else if (!isDead)
                    {
                        _statusEffects.TrySetStatusEffectDuration(patient, SleepingSystem.StatusEffectForcedSleeping, AnesthesiaDuration);
                        if (!HasComp<SleepingComponent>(patient))
                            _sleeping.TrySleeping(patient);
                    }
                }

                var bloodPct = _bloodstream.GetBloodLevelPercentage(patient);
                if (bloodPct < 0.80f)
                {
                    if (!warned && (table.PatientExamFlags & ExamFlagLowBlood) == 0 && curTime >= table.NextPopupTime)
                    {
                        table.PatientExamFlags |= ExamFlagLowBlood;
                        table.NextPopupTime = curTime + PopupThrottle;
                        var bType = TryComp<BloodTypeComponent>(patient, out var bt)
                            ? _bloodType.FormatBloodType(bt.BloodType)
                            : "?";
                        _popup.PopupEntity(
                            Loc.GetString("st-optable-warn-blood", ("percent", $"{bloodPct * 100f:F0}"), ("type", bType)),
                            uid,
                            PopupType.MediumCaution);
                        warned = true;
                    }
                }
                else
                {
                    table.PatientExamFlags &= unchecked((byte) ~ExamFlagLowBlood);
                }

                if (isDead)
                {
                    if (!warned && (table.PatientExamFlags & ExamFlagNotAwake) == 0 && curTime >= table.NextPopupTime)
                    {
                        table.PatientExamFlags |= ExamFlagNotAwake;
                        table.NextPopupTime = curTime + PopupThrottle;
                        _popup.PopupEntity(Loc.GetString("st-optable-warn-dead"), uid, PopupType.LargeCaution);
                    }
                }
                else if (_mobState.IsCritical(patient))
                {
                    if (!warned && (table.PatientExamFlags & ExamFlagNotAwake) == 0 && curTime >= table.NextPopupTime)
                    {
                        table.PatientExamFlags |= ExamFlagNotAwake;
                        table.NextPopupTime = curTime + PopupThrottle;
                        _popup.PopupEntity(Loc.GetString("st-optable-warn-unconscious"), uid, PopupType.MediumCaution);
                    }
                }
                else
                {
                    table.PatientExamFlags &= unchecked((byte) ~ExamFlagNotAwake);
                }

                break;
            }
        }
    }
}

