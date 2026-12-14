using Content.Server.Stack;
using Content.Shared._RMC14.Marines;
using Content.Shared._RMC14.Requisitions.Components;
using Content.Shared._RMC14.Rules;
using Content.Shared._Stories.BlackMarket;
using Content.Shared.Cargo.Components;
using Content.Shared.GameTicking;
using Content.Shared.Stacks;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Stories.BlackMarket;

public sealed class BlackMarketBalanceSystem : EntitySystem
{
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly StackSystem _stack = default!;

    private static readonly EntProtoId HackingDevicePrototype = "RMCBlackMarketHackingDevice";

    private readonly Dictionary<MapId, List<EntityCoordinates>> _spawnPointsByMap = new();
    private bool _hackingDevicesSpawned;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BlackMarketHackingSpawnPointComponent, MapInitEvent>(OnHackingSpawnPointMapInit);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestartCleanup);
    }

    private void OnHackingSpawnPointMapInit(Entity<BlackMarketHackingSpawnPointComponent> ent, ref MapInitEvent args)
    {
        var xform = Transform(ent);
        if (xform.MapID == MapId.Nullspace)
            return;

        if (!_spawnPointsByMap.TryGetValue(xform.MapID, out var list))
        {
            list = new List<EntityCoordinates>();
            _spawnPointsByMap[xform.MapID] = list;
        }

        list.Add(xform.Coordinates);
    }

    private void OnRoundRestartCleanup(RoundRestartCleanupEvent ev)
    {
        _spawnPointsByMap.Clear();
        _hackingDevicesSpawned = false;
    }

    public void BalanceColonyCash(Entity<CMDistressSignalRuleComponent> rule)
    {
        var planetMaps = new HashSet<MapId>();
        var planetQuery = EntityQueryEnumerator<RMCPlanetComponent, TransformComponent>();
        while (planetQuery.MoveNext(out _, out _, out var xform))
        {
            planetMaps.Add(xform.MapID);
        }

        if (planetMaps.Count == 0)
            return;

        var entries = new List<(EntityUid Uid, StackComponent Stack, int OriginalCount)>();
        long totalCash = 0;

        var cashQuery = EntityQueryEnumerator<CashComponent, StackComponent, TransformComponent>();
        while (cashQuery.MoveNext(out var uid, out _, out var stack, out var xform))
        {
            if (TerminatingOrDeleted(uid) ||
                !planetMaps.Contains(xform.MapID) ||
                HasComp<RMCBlackMarketCounterfeitCashComponent>(uid) ||
                stack.Count <= 0)
            {
                continue;
            }

            entries.Add((uid, stack, stack.Count));
            totalCash += stack.Count;
        }

        var maxCash = Math.Max(0, rule.Comp.ColonyCashBudget);
        if (totalCash <= maxCash)
            return;

        if (maxCash == 0)
        {
            foreach (var entry in entries)
            {
                QueueDel(entry.Uid);
            }
            return;
        }

        var scale = (double) maxCash / totalCash;
        var allocations = new List<(EntityUid Uid, StackComponent Stack, int OriginalCount, int Allocated, double Remainder)>(entries.Count);
        var allocatedSum = 0;

        foreach (var entry in entries)
        {
            var exact = entry.OriginalCount * scale;
            var floored = (int) Math.Floor(exact);
            var remainder = exact - floored;
            allocatedSum += floored;
            allocations.Add((entry.Uid, entry.Stack, entry.OriginalCount, floored, remainder));
        }

        var remaining = maxCash - allocatedSum;
        if (remaining > 0)
        {
            _random.Shuffle(allocations);
            allocations.Sort((a, b) => b.Remainder.CompareTo(a.Remainder));

            for (var i = 0; i < remaining && i < allocations.Count; i++)
            {
                var item = allocations[i];
                allocations[i] = (item.Uid, item.Stack, item.OriginalCount, item.Allocated + 1, item.Remainder);
            }
        }

        foreach (var item in allocations)
        {
            if (item.Allocated <= 0)
                QueueDel(item.Uid);
            else if (item.Allocated != item.OriginalCount)
                _stack.SetCount(item.Uid, item.Allocated, item.Stack);
        }
    }

    public void SpawnBlackMarketHackingDevices(Entity<CMDistressSignalRuleComponent> rule)
    {
        if (_hackingDevicesSpawned)
            return;

        _hackingDevicesSpawned = true;

        var planetMaps = new HashSet<MapId>();
        var planetQuery = EntityQueryEnumerator<RMCPlanetComponent, TransformComponent>();
        while (planetQuery.MoveNext(out _, out _, out var xform))
        {
            planetMaps.Add(xform.MapID);
        }

        var almayerMaps = new HashSet<MapId>();
        var almayerQuery = EntityQueryEnumerator<AlmayerComponent, TransformComponent>();
        while (almayerQuery.MoveNext(out _, out _, out var xform))
        {
            almayerMaps.Add(xform.MapID);
        }

        var deviceQuery = EntityQueryEnumerator<RMCBlackMarketHackingDeviceComponent, TransformComponent>();
        while (deviceQuery.MoveNext(out var uid, out _, out var xform))
        {
            if (!planetMaps.Contains(xform.MapID) && !almayerMaps.Contains(xform.MapID))
                continue;

            if (!_spawnPointsByMap.TryGetValue(xform.MapID, out var list))
            {
                list = new List<EntityCoordinates>();
                _spawnPointsByMap[xform.MapID] = list;
            }

            list.Add(xform.Coordinates);
            QueueDel(uid);
        }

        TrySpawnOnMaps(planetMaps, rule.Comp.BlackMarketHackingDevicePlanetChance);
        TrySpawnOnMaps(almayerMaps, rule.Comp.BlackMarketHackingDeviceAlmayerChance);
    }

    private void TrySpawnOnMaps(HashSet<MapId> maps, float chance)
    {
        if (maps.Count == 0 || chance <= 0f)
            return;

        var candidates = new List<EntityCoordinates>();
        foreach (var mapId in maps)
        {
            if (!_spawnPointsByMap.TryGetValue(mapId, out var list))
                continue;

            foreach (var coords in list)
            {
                if (!TerminatingOrDeleted(coords.EntityId))
                    candidates.Add(coords);
            }
        }

        if (candidates.Count == 0)
            return;

        if (_random.Prob(Math.Clamp(chance, 0f, 1f)))
            Spawn(HackingDevicePrototype, _random.Pick(candidates));
    }
}
