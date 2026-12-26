using Content.Shared._RMC14.Xenonids;
using Content.Shared._RMC14.Xenonids.Hive;
using Content.Shared._RMC14.Xenonids.ManageHive.Boons;
using Content.Shared.Alert;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Stories.Xenonids.ManageHive.Boons;

/// Система, которая прослушивает события активации даров улья и накладывает
/// соответствующие алерты (иконки в UI) на всех ксеноморфов того же улья.
/// Был вариант встроить в HiveBoonSystem, но всякое бывает.
/// Не изменяет HiveBoonSystem - только расширяет его поведение через подписку на события.
public sealed partial class HiveBoonAlertSystem : EntitySystem
{
    // Зависимости, внедряемые через Dependency Injection.
    // AlertsSystem - для показа/скрытия алертов.
    // SharedXenoHiveSystem - для проверки, принадлежат ли ксеноморф и дар одному улью.
    // IGameTiming - для отслеживания времени окончания действия алертов.
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private SharedXenoHiveSystem _hive = default!;
    [Dependency] private IGameTiming _timing = default!;

    // Хранилище активных алертов: (Хайв, ID алерта) -> время окончания.
    // Нужно, чтобы автоматически снимать алерт по истечении Duration дара,
    // а также чтобы новые ксеноморфы могли получить уже активные алерты своего улья.
    private readonly Dictionary<(EntityUid Hive, ProtoId<AlertPrototype> AlertId), TimeSpan> _activeHiveBoons = new();

    // Время следующей периодической проверки новых ксеноморфов.
    private TimeSpan _nextCheck;

    // Соответствие ID прототипа дара -> ID прототипа алерта.
    // Ключ — это ID сущности-дара (например, "RMCHiveBoonAggression"),
    // значение — ID алерта из YAML (например, "HiveBoonAggression").

    private static readonly Dictionary<string, ProtoId<AlertPrototype>> BoonToAlert = new()
    {
        { "RMCHiveBoonFireResistance",   "HiveBoonFireResistance" },
        { "RMCHiveBoonEvolution",        "HiveBoonEvolution" },
        { "RMCHiveBoonEvolutionMajor",   "HiveBoonEvolutionMajor" },
        { "RMCHiveBoonAggression",       "HiveBoonAggression" },
        { "RMCHiveBoonAggressionMajor",  "HiveBoonAggressionMajor" },
        { "RMCHiveBoonFortification",    "HiveBoonFortification" },
        { "RMCHiveBoonAdaptability",     "HiveBoonAdaptability" },
    };

    public override void Initialize()
    {
        base.Initialize();

        // Слушаем события активации даров.
        // Все эти события наследуются от HiveBoonEvent, поэтому в обработчике
        // можно обращаться к ev.Boon (сущность дара) и ev.Hive (улей).
        // События King и LarvaSurge не будут подписываться, т.к. у них нет Duration,
        // и алерт для них не имеет смысла (King спавнит кокон, LarvaSurge — мгновенный эффект).
        // TODO можно создать позже временнЫе статус-эффекты для них, ради красоты. Фича для фичи.
        SubscribeLocalEvent<HiveBoonActivateFireResistanceEvent>(OnBoonActivated);
        SubscribeLocalEvent<HiveBoonActivateEvolutionEvent>(OnBoonActivated);
        SubscribeLocalEvent<HiveBoonActivateAggressionEvent>(OnBoonActivated);
        SubscribeLocalEvent<HiveBoonActivateFortificationEvent>(OnBoonActivated);
        SubscribeLocalEvent<HiveBoonActivateAdaptabilityEvent>(OnBoonActivated);
    }

    /// Общий обработчик для всех событий активации даров.
    /// Определяет, какой алерт показывать, и накладывает его на ксеноморфов улья.
    private void OnBoonActivated<T>(T ev) where T : HiveBoonEvent
    {
        // Получаем ID прототипа дара.
        // Prototype(ev.Boon)?.ID возвращает строку вроде "RMCHiveBoonAggressionMajor".
        // По ID прототипа можно различить дар и большой дар.
        var boonProtoId = Prototype(ev.Boon)?.ID;
        if (boonProtoId == null)
            return;

        // Ищем соответствующий алерт в словарике.
        // Если дар не в словаре (например, King или LarvaSurge), просто скипаем.
        if (!BoonToAlert.TryGetValue(boonProtoId, out var alertProtoId))
            return;

        // Берём длительность из HiveBoonDefinitionComponent.
        // Если Duration не задан то используем резервное значение 5 минут.
        var duration = TryComp(ev.Boon, out HiveBoonDefinitionComponent? def) && def.Duration > TimeSpan.Zero
            ? def.Duration
            : TimeSpan.FromMinutes(5);

        ApplyBoonAlert(ev.Boon, alertProtoId, duration);
    }

    /// Накладываем алерт-статус-эффект на всех ксеноморфов того же улья, что и дар.
    private void ApplyBoonAlert(EntityUid boon, ProtoId<AlertPrototype> alertProtoId, TimeSpan duration)
    {
        // Вычисляем время окончания действия алерта.
        var endTime = _timing.CurTime + duration;

        // Получаем улей дара — будем хранить активный алерт по улью,
        // чтобы новые ксеноморфы могли его увидеть.
        if (_hive.GetHive(boon) is not { } hive)
            return;

        // Запоминаем время окончания для автоматического снятия.
        _activeHiveBoons[(hive.Owner, alertProtoId)] = endTime;

        // Перебираем всех ксеноморфов на сервере.
        var xenos = EntityQueryEnumerator<XenoComponent>();
        while (xenos.MoveNext(out var uid, out _))
        {
            // Показываем алерт только ксеноморфам того же улья, что и дар.
            // _hive.FromSameHive(uid, boon) проверяет принадлежность к одному улью.
            if (!_hive.FromSameHive(uid, boon))
                continue;

            // Показываем алерт. AlertsSystem сам добавит иконку в панель справа.
            _alerts.ShowAlert(uid, alertProtoId);
        }
    }

    /// Каждый тик проверяет, не истекло ли время действия какого-либо алерта,
    /// и снимает истёкшие. А также раз в секунду проверяет новых ксеноморфов,
    /// чтобы выдать им алерты уже активных даров их улья.
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var toRemove = new List<(EntityUid Hive, ProtoId<AlertPrototype> AlertId)>();

        // Собираем все истёкшие алерты.
        foreach (var ((hive, alertId), endTime) in _activeHiveBoons)
        {
            if (now >= endTime)
                toRemove.Add((hive, alertId));
        }

        // Снимаем их и удаляем из хранилища.
        foreach (var (hive, alertId) in toRemove)
        {
            _activeHiveBoons.Remove((hive, alertId));

            // Снимаем алерт со всех ксеноморфов этого улья.
            var xenos = EntityQueryEnumerator<XenoComponent>();
            while (xenos.MoveNext(out var uid, out _))
            {
                if (_hive.IsMember(uid, hive))
                    _alerts.ClearAlert(uid, alertId);
            }
        }

        // Раз в секунду проверяем, все ли ксеноморфы имеют нужные алерты.
        // Это нужно, чтобы новые ксеноморфы (из ядра, пилона, эволюции и т.д.)
        // тоже получали алерты активных даров, без подписки на другие события, чтобы избежать конфликтов.
        if (now < _nextCheck)
            return;

        _nextCheck = now + TimeSpan.FromSeconds(1);

        if (_activeHiveBoons.Count == 0)
            return;

        var allXenos = EntityQueryEnumerator<XenoComponent>();
        while (allXenos.MoveNext(out var xenoUid, out _))
        {
            if (_hive.GetHive(xenoUid) is not { } xenoHive)
                continue;

            foreach (var ((hiveId, alertId), endTime) in _activeHiveBoons)
            {
                if (hiveId != xenoHive.Owner || now >= endTime)
                    continue;

                // ShowAlert: если алерт уже показан с теми же параметрами,
                // повторный вызов ничего не делает.
                _alerts.ShowAlert(xenoUid, alertId);
            }
        }
    }
}
