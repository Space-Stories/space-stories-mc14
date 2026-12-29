using Content.Server._RMC14.Power;
using Content.Shared._RMC14.CCVar;
using Content.Shared._RMC14.Nuke;
using Content.Shared._RMC14.Power;
using Content.Shared._RMC14.Repairable;
using Content.Shared._RMC14.Sensor;
using Content.Shared._RMC14.Vents;
using Content.Shared._RMC14.Xenonids.Construction.Tunnel;
using Content.Shared.Damage;
using Content.Shared.GameTicking;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._RMC14.Nuke;

public sealed partial class RMCNukeSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private IEntityManager _entity = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SensorTowerSystem _sensorTower = default!;
    [Dependency] private RMCPowerSystem _power = default!;

    private readonly DamageSpecifier _damage = new() { DamageDict = { ["Blunt"] = 1e5, ["Heat"] = 1e5 } };
    private EntityQuery<RMCApcComponent> _apc;
    private EntityQuery<RMCRepairableComponent> _repairable;
    private EntityQuery<RMCNukeShelterComponent> _shelter;
    // Stories-ScuttleNukeOptimization-Start
    private EntityQuery<MapComponent> _map;
    private EntityQuery<MapGridComponent> _grid;

    private int _chunkSize;
    private float _maxProcessingTimeMs;
    private readonly Stopwatch _stopwatch = new();
    private readonly Dictionary<MapId, bool> _pendingFirstPass = new();
    private readonly Dictionary<MapId, bool> _pendingSecondPass = new();
    private readonly List<EntityUid> _toKill = [];
    private readonly List<EntityUid> _toDamage = [];
    private readonly List<EntityUid> _toDelete = [];
    private readonly HashSet<EntityUid> _queued = [];
    // Stories-ScuttleNukeOptimization-End

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnCleanup);
        Subs.CVar(_config, RMCCVars.RMCNukeChunkSize, v => _chunkSize = v, true);
        // Stories-ScuttleNukeOptimization-Start
        Subs.CVar(_config, RMCCVars.RMCNukeMaxProcessingTimeMs, v => _maxProcessingTimeMs = v, true);
        // Stories-ScuttleNukeOptimization-End

        _apc = GetEntityQuery<RMCApcComponent>();
        _repairable = GetEntityQuery<RMCRepairableComponent>();
        _shelter = GetEntityQuery<RMCNukeShelterComponent>();
        // Stories-ScuttleNukeOptimization-Start
        _map = GetEntityQuery<MapComponent>();
        _grid = GetEntityQuery<MapGridComponent>();
        // Stories-ScuttleNukeOptimization-End
    }

    public void OnCleanup(RoundRestartCleanupEvent ev)
    {
        // Stories-ScuttleNukeOptimization-Start
        _pendingFirstPass.Clear();
        _pendingSecondPass.Clear();
        _toKill.Clear();
        _toDamage.Clear();
        _toDelete.Clear();
        _queued.Clear();
        // Stories-ScuttleNukeOptimization-End
    }

    // Stories-ScuttleNukeOptimization-Start
    private void MarkForDestruction(Dictionary<MapId, bool> maps)
    {
        var living = EntityQueryEnumerator<DamageableComponent, TransformComponent>();
        var tunnels = EntityQueryEnumerator<XenoTunnelComponent, TransformComponent>();
        var vents = EntityQueryEnumerator<VentCrawlableComponent, TransformComponent>();
        while (living.MoveNext(out var uid, out _, out var transform))
        {
            if (!maps.TryGetValue(transform.MapID, out var spareShelters))
                continue;

            if (spareShelters && IsSheltered(uid, transform))
                continue;

            AddNukeTarget(uid);
        }
        while (tunnels.MoveNext(out var uid, out _, out var transform))
        {
            if (!maps.ContainsKey(transform.MapID))
                continue;

            AddNukeTarget(uid);
        }
        while (vents.MoveNext(out var uid, out _, out var transform))
        {
            if (!maps.ContainsKey(transform.MapID))
                continue;

            AddNukeTarget(uid);
        }
    }

    private void ProcessChunk()
    {
        if (_pendingFirstPass.Count == 0 &&
            _pendingSecondPass.Count == 0 &&
            _toKill.Count == 0 &&
            _toDamage.Count == 0 &&
            _toDelete.Count == 0)
        {
            return;
        }

        if (_pendingFirstPass.Count > 0)
        {
            DestroySpecialBuildings(_pendingFirstPass);
            MarkForDestruction(_pendingFirstPass);
            foreach (var (mapId, spareShelters) in _pendingFirstPass)
            {
                if (_pendingSecondPass.TryGetValue(mapId, out var existing))
                    _pendingSecondPass[mapId] = existing && spareShelters;
                else
                    _pendingSecondPass[mapId] = spareShelters;
            }

            _pendingFirstPass.Clear();
            return;
        }

        _stopwatch.Restart();
        var counter = 0;

        while (counter < _chunkSize &&
               (counter == 0 || _stopwatch.Elapsed.TotalMilliseconds < _maxProcessingTimeMs) &&
               _toKill.Count > 0)
        {
            var uid = _toKill.Pop();
            if (TerminatingOrDeleted(uid) || _mobState.IsDead(uid))
                continue;

            _damageable.TryChangeDamage(uid, _damage, true);
            counter++;
        }

        while (counter < _chunkSize &&
               (counter == 0 || _stopwatch.Elapsed.TotalMilliseconds < _maxProcessingTimeMs) &&
               _toDamage.Count > 0)
        {
            var uid = _toDamage.Pop();
            if (TerminatingOrDeleted(uid))
                continue;

            _damageable.TryChangeDamage(uid, _damage, true);
            counter++;
        }

        while (counter < _chunkSize &&
               (counter == 0 || _stopwatch.Elapsed.TotalMilliseconds < _maxProcessingTimeMs) &&
               _toDelete.Count > 0)
        {
            var uid = _toDelete.Pop();
            if (TerminatingOrDeleted(uid))
                continue;

            _entity.TryQueueDeleteEntity(uid);
            counter++;
        }

        if (_toKill.Count == 0 && _toDamage.Count == 0 && _toDelete.Count == 0)
        {
            _queued.Clear();

            if (_pendingSecondPass.Count > 0)
            {
                MarkForDestruction(_pendingSecondPass);
                _pendingSecondPass.Clear();
            }
        }
    }

    private void DestroySpecialBuildings(Dictionary<MapId, bool> maps)
    {
        var sensors = EntityQueryEnumerator<SensorTowerComponent, TransformComponent>();
        var generators = EntityQueryEnumerator<RMCFusionReactorComponent, TransformComponent>();
        while (sensors.MoveNext(out var uid, out var sensor, out var transform))
        {
            if (!maps.ContainsKey(transform.MapID))
                continue;

            _sensorTower.FullyDestroy(new(uid, sensor));
        }
        while (generators.MoveNext(out var uid, out var generator, out var transform))
        {
            if (!maps.ContainsKey(transform.MapID))
                continue;

            _power.FullyDestroy(new(uid, generator));
        }
    }

    private bool IsSheltered(EntityUid uid, TransformComponent transform)
    {
        return _shelter.HasComp(uid) || _shelter.HasComp(transform.ParentUid);
    }

    private void AddNukeTarget(EntityUid uid)
    {
        if (TerminatingOrDeleted(uid) || _map.HasComp(uid) || _grid.HasComp(uid) || _mobState.IsDead(uid))
            return;

        if (!_queued.Add(uid))
            return;

        if (HasComp<MobStateComponent>(uid))
            _toKill.Add(uid);
        else if (_repairable.HasComp(uid) || _apc.HasComp(uid))
            _toDamage.Add(uid);
        else
            _toDelete.Add(uid);
    }

    public void NukeMap(MapId mapId, bool spareShelters)
    {
        if (_pendingFirstPass.TryGetValue(mapId, out var existing))
            _pendingFirstPass[mapId] = existing && spareShelters;
        else
            _pendingFirstPass[mapId] = spareShelters;
    }
    // Stories-ScuttleNukeOptimization-End

    public override void Update(float frameTime)
    {
        ProcessChunk();
    }
}
