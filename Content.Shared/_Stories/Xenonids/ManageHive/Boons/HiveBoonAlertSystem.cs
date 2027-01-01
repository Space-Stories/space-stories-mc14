using Content.Shared._RMC14.Xenonids;
using Content.Shared._RMC14.Xenonids.Evolution;
using Content.Shared._RMC14.Xenonids.Hive;
using Content.Shared._RMC14.Xenonids.ManageHive.Boons;
using Content.Shared.Alert;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Stories.Xenonids.ManageHive.Boons;

public sealed partial class HiveBoonAlertSystem : EntitySystem
{
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private SharedXenoHiveSystem _hive = default!;
    [Dependency] private IGameTiming _timing = default!;

    private readonly Dictionary<(EntityUid Hive, ProtoId<AlertPrototype> AlertId), TimeSpan>
        _activeHiveBoons = new();

    // =====================================================================
    // КАК ДОБАВИТЬ НОВЫЙ ДАР: см. Content.Shared\_Stories\Xenonids\ManageHive\Boons\README.md
    // =====================================================================
    private static readonly Dictionary<string, ProtoId<AlertPrototype>> BoonToAlert = new()
    {
        { "RMCHiveBoonFireResistance",   "HiveBoonFireResistance" },
        { "RMCHiveBoonEvolution",        "HiveBoonEvolution" },
        { "RMCHiveBoonEvolutionMajor",   "HiveBoonEvolutionMajor" },
        { "RMCHiveBoonAggression",       "HiveBoonAggression" },
        { "RMCHiveBoonAggressionMajor",  "HiveBoonAggressionMajor" },
        { "RMCHiveBoonFortification",    "HiveBoonFortification" },
        { "RMCHiveBoonAdaptability",     "HiveBoonAdaptability" },
     // { "RMCHiveBoonSpeed",            "HiveBoonSpeed" },  // пример
    };

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HiveBoonActivateFireResistanceEvent>(OnBoonActivated);
        SubscribeLocalEvent<HiveBoonActivateEvolutionEvent>(OnBoonActivated);
        SubscribeLocalEvent<HiveBoonActivateAggressionEvent>(OnBoonActivated);
        SubscribeLocalEvent<HiveBoonActivateFortificationEvent>(OnBoonActivated);
        SubscribeLocalEvent<HiveBoonActivateAdaptabilityEvent>(OnBoonActivated);

        // Ловим появление новых ксено вместо update

        SubscribeLocalEvent<HiveMemberComponent, ComponentInit>(OnHiveMemberInit);
        SubscribeLocalEvent<XenoComponent, AfterNewXenoEvolvedEvent>(OnAfterXenoEvolved);
    }

    private void OnHiveMemberInit(EntityUid uid, HiveMemberComponent comp, ComponentInit args)
    {
        if (!HasComp<XenoComponent>(uid))
            return;

        ApplyActiveBoonAlerts(uid);
    }

    private void OnAfterXenoEvolved(EntityUid uid, XenoComponent xeno, AfterNewXenoEvolvedEvent args)
    {
        Timer.Spawn(TimeSpan.FromSeconds(3), () => ApplyActiveBoonAlerts(uid)); // Отложить 3 секунды, чтобы не вызвать баг
    }
    /// <summary>
    /// Общий обработчик активации даров.
    /// </summary>
    private void OnBoonActivated<T>(T ev) where T : HiveBoonEvent
    {
        var boonProtoId = Prototype(ev.Boon)?.ID;
        if (boonProtoId == null || !BoonToAlert.TryGetValue(boonProtoId, out var alertProtoId))
            return;

        var duration = TryComp(ev.Boon, out HiveBoonDefinitionComponent? def) && def.Duration > TimeSpan.Zero
            ? def.Duration
            : TimeSpan.FromMinutes(5);

        ApplyBoonAlert(ev.Boon, alertProtoId, duration);
    }

    /// <summary>
    /// Накладываем алерт на всех ксеноморфов улья и запоминаем время окончания.
    /// </summary>
    private void ApplyBoonAlert(EntityUid boon, ProtoId<AlertPrototype> alertProtoId, TimeSpan duration)
    {
        if (_hive.GetHive(boon) is not { } hive)
            return;

        var endTime = _timing.CurTime + duration;
        _activeHiveBoons[(hive.Owner, alertProtoId)] = endTime;

        var xenos = EntityQueryEnumerator<XenoComponent>();
        while (xenos.MoveNext(out var uid, out _))
        {
            if (_hive.FromSameHive(uid, boon))
                _alerts.ShowAlert(uid, alertProtoId);
        }
    }

    /// <summary>
    /// Выдаёт все активные алерты улья конкретному ксеноморфу.
    /// </summary>
    private void ApplyActiveBoonAlerts(EntityUid xenoUid)
    {
        if (_hive.GetHive(xenoUid) is not { } xenoHive)
            return;

        var now = _timing.CurTime;

        foreach (var ((hiveId, alertId), endTime) in _activeHiveBoons)
        {
            if (hiveId == xenoHive.Owner && now < endTime)
                _alerts.ShowAlert(xenoUid, alertId);
        }
    }

    /// <summary>
    /// Только снятие истёкших алертов. Без периодических проверок
    /// </summary>
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var toRemove = new List<(EntityUid Hive, ProtoId<AlertPrototype> AlertId)>();

        // Собираем истёкшие
        foreach (var ((hive, alertId), endTime) in _activeHiveBoons)
        {
            if (now >= endTime)
                toRemove.Add((hive, alertId));
        }

        // Снимаем и удаляем
        foreach (var (hive, alertId) in toRemove)
        {
            _activeHiveBoons.Remove((hive, alertId));

            var xenos = EntityQueryEnumerator<XenoComponent>();
            while (xenos.MoveNext(out var uid, out _))
            {
                if (_hive.IsMember(uid, hive))
                    _alerts.ClearAlert(uid, alertId);
            }
        }
    }
}
