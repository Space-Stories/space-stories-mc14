using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Shared._RMC14.ARES.Logs;
using Content.Shared._RMC14.Weapons.Ranged.IFF;
using Content.Shared._Stories.ZLevels.Core.EntitySystems;
using Content.Shared.Clock;
using Content.Shared.Coordinates;
using Content.Shared.GameTicking;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._RMC14.ARES;

public sealed partial class ARESCoreSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedGameTicker _ticker = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private SharedZLevelsSystem _zLevels = default!; // Stories-ZLevels


    private List<Entity<ARESCoreComponent>> _cores = new();

    private static readonly EntProtoId<IFFFactionComponent> MarineFaction = "FactionMarine";

    public override void Initialize()
    {
        SubscribeLocalEvent<ARESCoreComponent, EntityTerminatingEvent>(OnEntityTerminating);
        SubscribeLocalEvent<ARESCoreComponent, ComponentRemove>(OnComponentRemove);
    }

    private void OnComponentRemove(Entity<ARESCoreComponent> ent, ref ComponentRemove args)
    {
        IndexRemove(ent);
    }

    private void OnEntityTerminating(Entity<ARESCoreComponent> ent, ref EntityTerminatingEvent args)
    {
        IndexRemove(ent);
    }

    private void IndexRemove(Entity<ARESCoreComponent> ent)
    {
        if (_cores.Contains(ent))
        {
            _cores.Remove(ent);
        }
    }

    /// <summary>
    /// Returns a Core for a specific faction.
    /// </summary>
    /// <param name="faction">Faction ID</param>
    /// <param name="ares">The returned entity</param>
    /// <returns></returns>
    public bool TryGetARES(EntProtoId<IFFFactionComponent> faction, [NotNullWhen(true)] out Entity<ARESCoreComponent>? ares)
    {
        foreach (var core in _cores)
        {
            if (core.Comp.Faction != faction)
                continue;
            ares = (core.Owner, core.Comp);
            return true;
        }

        var query = EntityQueryEnumerator<ARESCoreComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Faction != faction)
                continue;
            _cores.Add((uid, comp));
            ares = (uid, comp);
            return true;
        }

        ares = null;
        return false;
    }

    /// <summary>
    /// Returns a Core on a specific map.
    /// </summary>
    /// <param name="mapId">The map ID the core is on</param>
    /// <param name="ares">The returned entity</param>
    /// <returns></returns>
    public bool TryGetARES(MapId mapId, [NotNullWhen(true)] out Entity<ARESCoreComponent>? ares)
    {
        foreach (var core in _cores)
        {
            // Stories-ZLevels-Start
            if (!_zLevels.AreInSameNetwork(_transform.GetMapId(core.Owner), mapId))
            // Stories-ZLevels-End
                continue;
            ares = (core.Owner, core.Comp);
            return true;
        }

        var query = EntityQueryEnumerator<ARESCoreComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            // Stories-ZLevels-Start
            if (!_zLevels.AreInSameNetwork(_transform.GetMapId(uid), mapId))
            // Stories-ZLevels-End
                continue;
            ares = (uid, comp);
            return true;
        }

        ares = null;
        return false;
    }

    /// <summary>
    /// Returns a Core on a specific map.
    /// </summary>
    /// <param name="map">The map the core is on</param>
    /// <param name="ares">The returned entity</param>
    /// <returns></returns>
    public bool TryGetARES(Entity<MapComponent> map, [NotNullWhen(true)] out Entity<ARESCoreComponent>? ares)
    {
        foreach (var core in _cores)
        {
            // Stories-ZLevels-Start
            if (!_zLevels.AreInSameNetwork(_transform.GetMap(core.Owner), map.Owner))
            // Stories-ZLevels-End
                continue;
            ares = (core.Owner, core.Comp);
            return true;
        }

        var query = EntityQueryEnumerator<ARESCoreComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            // Stories-ZLevels-Start
            if (!_zLevels.AreInSameNetwork(_transform.GetMap(uid), map.Owner))
            // Stories-ZLevels-End
                continue;
            ares = (uid, comp);
            return true;
        }

        ares = null;
        return false;
    }

    /// <summary>
    /// Returns a Core on a specific map.
    /// </summary>
    /// <param name="entity">The entity on the map shared with the ares core.</param>
    /// <param name="ares">The returned entity</param>
    /// <returns></returns>
    public bool TryGetARES(EntityUid entity, [NotNullWhen(true)] out Entity<ARESCoreComponent>? ares)
    {
        // Stories-ZLevels-Start
        var entityMap = _transform.GetMap(entity);
        foreach (var core in _cores)
        {
            if (!_zLevels.AreInSameNetwork(_transform.GetMap(core.Owner), entityMap))
                continue;
            ares = (core.Owner, core.Comp);
            return true;
        }

        var query = EntityQueryEnumerator<ARESCoreComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!_zLevels.AreInSameNetwork(_transform.GetMap(uid), entityMap))
                continue;
            ares = (uid, comp);
            return true;
        }
        // Stories-ZLevels-End

        ares = null;
        return false;
    }

    /// <summary>
    /// Will return the marine ARES core if none exists it will spawn an entity with the name ARES v3.2 and use it for announcements.
    /// </summary>
    /// <returns></returns>
    [Obsolete("Use TryGetARES() Methods")]
    public EntityUid EnsureMarineARES()
    {
        if (TryGetARES(MarineFaction , out var alert) && alert != null)
            return alert.Value;

        var uid = Spawn();
        _metaData.SetEntityName(uid, "ARES v3.2");
        return (uid);
    }

    // Logs

    public void CreateARESLog(EntProtoId<ARESLogTypeComponent> logType, string message, EntityUid aiCore)
    {
        if (!TryComp(aiCore, out ARESCoreComponent? core) || _net.IsClient)
            return;

        var query = EntityQuery<GlobalTimeManagerComponent>().FirstOrDefault();
        var worldTime = (query?.TimeOffset ?? TimeSpan.Zero) + _ticker.RoundDuration();
        var worldDate = (query?.DateOffset ?? DateTime.Today.AddYears(100))
                        + worldTime;
        var time = worldDate.ToString("dd - HH:mm");

        // Stories-Ares-Start
        var entries = core.Logs.GetOrNew(logType);
        while (entries.Count >= Math.Max(1, core.MaxLogs))
            entries.RemoveAt(0);
        // Stories-Ares-End
        core.Logs.GetOrNew(logType).Add($"{time} | {message}");
        var ev = new ARESLogUpdateEvent((aiCore, core)); // Stories-Ares
        RaiseLocalEvent(ev); // Stories-Ares
    }

    public void CreateARESLog(EntityUid entity, EntProtoId<ARESLogTypeComponent> logType, string message)
    {
        if (!TryGetARES(entity, out var ares) || ares == null)
            return;

        CreateARESLog(logType, message, ares.Value.Owner);
    }

    public void CreateARESLog(EntProtoId<IFFFactionComponent> faction,
        EntProtoId<ARESLogTypeComponent> logType,
        string message)
    {
        if (!TryGetARES(faction, out var ares) || ares == null)
            return;

        CreateARESLog(logType, message, ares.Value.Owner);
    }

    public bool PullARESLogs(EntityUid aiCore, EntProtoId<ARESLogTypeComponent>? logType, out List<string>? logs)
    {
        if (!TryComp(aiCore, out ARESCoreComponent? core))
        {
            logs = null;
            return false;
        }

        if (logType != null && core.Logs.TryGetValue(logType.Value, out var entries))
        {
            logs = entries;
            return true;
        }

        logs = null;
        return false;
    }

    // Stories-Ares-Start
    public bool DeleteLog(EntityUid aiCore, EntProtoId<ARESLogTypeComponent> type, int index, string expected)
    {
        if (!TryComp(aiCore, out ARESCoreComponent? core) || !core.Logs.TryGetValue(type, out var entries) ||
            index < 0 || index >= entries.Count || entries[index] != expected)
            return false;
        entries.RemoveAt(index);
        RaiseLocalEvent(new ARESLogUpdateEvent((aiCore, core)));
        return true;
    }
    // Stories-Ares-End
}
