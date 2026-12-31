using System.Numerics;
using Content.Server.Atmos.Components;
using Content.Shared._RMC14.Areas;
using Content.Shared._RMC14.Atmos;
using Content.Shared._RMC14.Entrenching;
using Content.Shared._RMC14.Rules;
using Content.Shared._RMC14.Vehicle;
using Content.Shared._Stories.Snowfall;
using Content.Shared._Stories.ZLevels;
using Content.Shared._Stories.ZLevels.Core.Components;
using Content.Shared._Stories.ZLevels.Core.EntitySystems;
using Content.Shared._Stories.ZLevels.Roof;
using Content.Shared.Light.Components;
using Content.Shared.Light.EntitySystems;
using Content.Shared.Maps;
using Content.Shared.Physics;
using Content.Shared.Tag;
using Content.Shared.Weather;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Stories.Snowfall;

public sealed partial class SnowfallSystem : EntitySystem
{
    private const float MeltCheckInterval = 0.5f;
    private const float NearbyMeltRadius = 1.85f;
    private const float DirectMeltRadiusSq = 0.55f * 0.55f;

    private static readonly SoundSpecifier PlowSound = new SoundPathSpecifier("/Audio/Effects/Footsteps/snowstep3.ogg");

    [Dependency] private AreaSystem _area = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private IComponentFactory _compFactory = default!;
    [Dependency] private HardpointSystem _hardpoints = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedRoofSystem _roof = default!;
    [Dependency] private TagSystem _tag = default!;
    [Dependency] private ITileDefinitionManager _tile = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedZLevelsSystem _zLevels = default!;

    private static readonly ProtoId<TagPrototype> PlatformTag = "Platform";
    private static readonly ProtoId<TagPrototype> StairsTag = "RMCStairs";
    private static readonly ProtoId<TagPrototype> WallTag = "Wall";

    private readonly List<(Vector2 Pos, float RangeSq)> _roofingEntities = new();
    private readonly List<EntityUid> _mapsAboveIds = new();
    private readonly List<(EntityUid Uid, MapGridComponent Grid, RoofComponent? Roof)> _mapsAbove = new();
    private readonly HashSet<Vector2i> _eligibleTiles = new();
    private readonly HashSet<Vector2i> _snowTiles = new();
    private readonly List<Vector2i> _toAdd = new();
    private readonly List<Vector2i> _toRemove = new();
    private readonly HashSet<Entity<SnowDriftComponent>> _nearbySnow = new();
    private readonly List<EntityUid> _installedHardpoints = new();
    private readonly HashSet<Entity<SnowDriftComponent>> _plowSnow = new();

    private EntityQuery<AirtightComponent> _airtightQuery;
    private EntityQuery<BarricadeComponent> _barricadeQuery;
    private EntityQuery<BlockWeatherComponent> _blockWeatherQuery;
    private EntityQuery<ZLevelHighGroundComponent> _highGroundQuery;
    private EntityQuery<PhysicsComponent> _physicsQuery;
    private EntityQuery<SnowDriftComponent> _snowQuery;
    private EntityQuery<VehicleSnowplowAttachmentComponent> _snowplowQuery;

    private float _meltTimer;

    public override void Initialize()
    {
        base.Initialize();

        _airtightQuery = GetEntityQuery<AirtightComponent>();
        _barricadeQuery = GetEntityQuery<BarricadeComponent>();
        _blockWeatherQuery = GetEntityQuery<BlockWeatherComponent>();
        _highGroundQuery = GetEntityQuery<ZLevelHighGroundComponent>();
        _physicsQuery = GetEntityQuery<PhysicsComponent>();
        _snowQuery = GetEntityQuery<SnowDriftComponent>();
        _snowplowQuery = GetEntityQuery<VehicleSnowplowAttachmentComponent>();

        SubscribeLocalEvent<HardpointSlotsComponent, MoveEvent>(OnVehicleMove);
    }

    private void OnVehicleMove(Entity<HardpointSlotsComponent> ent, ref MoveEvent args)
    {
        _installedHardpoints.Clear();
        _hardpoints.GetInstalledHardpoints(ent, _installedHardpoints);

        var hasSnowplow = false;
        foreach (var hardpoint in _installedHardpoints)
        {
            if (_snowplowQuery.HasComp(hardpoint) && _hardpoints.IsFunctionalHardpoint(hardpoint))
            {
                hasSnowplow = true;
                break;
            }
        }

        if (!hasSnowplow)
            return;

        var aabb = _lookup.GetWorldAABB(ent);
        _plowSnow.Clear();
        _lookup.GetEntitiesIntersecting(Transform(ent).MapID, aabb, _plowSnow);

        if (_plowSnow.Count == 0)
            return;

        _audio.PlayPvs(PlowSound, ent);
        foreach (var snow in _plowSnow)
        {
            if (!TerminatingOrDeleted(snow))
                QueueDel(snow);
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _meltTimer += frameTime;
        if (_meltTimer < MeltCheckInterval)
            return;

        _meltTimer -= MeltCheckInterval;

        var fireQuery = EntityQueryEnumerator<TileFireComponent, TransformComponent>();
        while (fireQuery.MoveNext(out _, out _, out var fireXform))
        {
            var fireMapPos = _transform.GetMapCoordinates(fireXform).Position;

            _nearbySnow.Clear();
            _lookup.GetEntitiesInRange(fireXform.Coordinates, NearbyMeltRadius, _nearbySnow);

            foreach (var snow in _nearbySnow)
            {
                if (TerminatingOrDeleted(snow))
                    continue;

                var snowPos = _transform.GetMapCoordinates(snow).Position;
                if ((snowPos - fireMapPos).LengthSquared() <= DirectMeltRadiusSq)
                {
                    QueueDel(snow);
                    continue;
                }

                snow.Comp.MeltProgress += MeltCheckInterval;
                if (snow.Comp.MeltProgress >= snow.Comp.MeltDuration)
                    QueueDel(snow);
            }
        }
    }

    public void GenerateSnowfall(RMCPlanet planet, EntityUid gridUid)
    {
        if (!planet.Proto.TryComp<SnowfallPlanetComponent>(out var config, _compFactory))
            return;

        if (config.Chance <= 0f || (config.Chance < 1f && !_random.Prob(config.Chance)))
            return;

        if (!TryComp<MapGridComponent>(gridUid, out var grid) ||
            !TryComp<AreaGridComponent>(gridUid, out var areaGrid))
        {
            return;
        }

        TryComp<RoofComponent>(gridUid, out var roofComp);
        TryComp<STOceanDeathMapComponent>(gridUid, out var oceanMap);
        TryComp<ZLevelRoofComponent>(gridUid, out var zRoof);
        var mapId = Transform(gridUid).MapID;

        _mapsAboveIds.Clear();
        _mapsAbove.Clear();
        if (TryComp<ZMapComponent>(gridUid, out var zMap))
        {
            _zLevels.GetAllMapsAbove((gridUid, zMap), _mapsAboveIds);
            foreach (var aboveUid in _mapsAboveIds)
            {
                if (!TryComp<MapGridComponent>(aboveUid, out var aboveGrid))
                    continue;

                TryComp<RoofComponent>(aboveUid, out var aboveRoof);
                _mapsAbove.Add((aboveUid, aboveGrid, aboveRoof));
            }
        }

        _roofingEntities.Clear();
        var roofQuery = EntityQueryEnumerator<RoofingEntityComponent, TransformComponent>();
        while (roofQuery.MoveNext(out _, out var roof, out var xform))
        {
            if (roof.CanMortarPlace || xform.MapID != mapId)
                continue;

            var pos = _transform.GetMapCoordinates(xform).Position;
            _roofingEntities.Add((pos, roof.Range * roof.Range));
        }

        _eligibleTiles.Clear();
        _snowTiles.Clear();

        var seed = _random.Next();
        var gridEnt = (gridUid, grid);
        var fullCoverage = config.Coverage >= 1f;

        foreach (var (indices, areaProto) in areaGrid.Areas)
        {
            if (!areaProto.TryGet(out var area, _prototypes, _compFactory) || !area.WeatherEnabled)
                continue;

            if (config.IgnoreLandingZone && area.LandingZone)
                continue;

            if (roofComp != null && _roof.IsRooved((gridUid, grid, roofComp), indices))
                continue;

            if (!_map.TryGetTileRef(gridUid, grid, indices, out var tileRef) ||
                !_tile.TryGetDefinition(tileRef.Tile.TypeId, out var tileDef) ||
                tileDef.ID == ContentTileDefinition.SpaceID)
            {
                continue;
            }

            if (IsIgnoredTile(tileDef.ID, config))
                continue;

            if (oceanMap != null && tileDef.ID == oceanMap.OceanTileId)
                continue;

            if (tileDef.ID == "STTileZLevelTransparent" || tileDef.ID == "CMShuttleTileInvisible")
                continue;

            if (zRoof != null && _mapsAbove.Count > 0 && IsCoveredByHigherZLevel(indices))
                continue;

            if (_roofingEntities.Count > 0 && IsWithinRoofingEntity(gridUid, indices))
                continue;

            if (HasBlockingEntity(gridEnt, indices))
                continue;

            _eligibleTiles.Add(indices);

            if (fullCoverage)
            {
                _snowTiles.Add(indices);
                continue;
            }

            var noise = SampleFbm(indices.X, indices.Y, config.NoiseScale, seed);
            if (noise < config.Coverage)
                _snowTiles.Add(indices);
        }

        if (!fullCoverage)
            SmoothSnowTiles();

        foreach (var indices in _snowTiles)
        {
            SpawnAtPosition(config.SnowPrototype, _map.ToCoordinates(gridUid, indices));
        }
    }

    private bool IsIgnoredTile(string tileId, SnowfallPlanetComponent config)
    {
        if (config.IgnoredTileIds.Contains(tileId))
            return true;

        foreach (var sub in config.IgnoredTileSubstrings)
        {
            if (tileId.Contains(sub, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private bool IsCoveredByHigherZLevel(Vector2i indices)
    {
        foreach (var (aboveUid, aboveGrid, aboveRoof) in _mapsAbove)
        {
            if (aboveRoof != null && _roof.IsRooved((aboveUid, aboveGrid, aboveRoof), indices))
                return true;

            if (_map.TryGetTileRef(aboveUid, aboveGrid, indices, out var aboveTile) &&
                !aboveTile.Tile.IsEmpty &&
                _tile.TryGetDefinition(aboveTile.Tile.TypeId, out var aboveDef) &&
                aboveDef.ID != ContentTileDefinition.SpaceID &&
                aboveDef.ID != "STTileZLevelTransparent" &&
                aboveDef.ID != "CMShuttleTileInvisible")
            {
                return true;
            }

            if (_area.TryGetArea((aboveUid, aboveGrid), indices, out var aboveArea, out _) &&
                !aboveArea.Value.Comp.WeatherEnabled)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsWithinRoofingEntity(EntityUid gridUid, Vector2i indices)
    {
        var worldPos = _transform.ToMapCoordinates(_map.ToCoordinates(gridUid, indices)).Position;
        foreach (var (pos, rangeSq) in _roofingEntities)
        {
            if ((worldPos - pos).LengthSquared() <= rangeSq)
                return true;
        }

        return false;
    }

    private bool HasBlockingEntity(Entity<MapGridComponent> grid, Vector2i indices)
    {
        var anchored = _map.GetAnchoredEntities(grid.Owner, grid.Comp, indices);
        while (anchored.MoveNext(out var uid))
        {
            if (_tag.HasTag(uid.Value, StairsTag) || _highGroundQuery.HasComp(uid.Value))
                return true;

            if (_tag.HasTag(uid.Value, PlatformTag) || _barricadeQuery.HasComp(uid.Value))
                continue;

            if (_snowQuery.HasComp(uid.Value) ||
                _blockWeatherQuery.HasComp(uid.Value) ||
                _tag.HasTag(uid.Value, WallTag))
            {
                return true;
            }

            if (_airtightQuery.TryComp(uid.Value, out var airtight) && airtight.AirBlocked)
                return true;

            if (_physicsQuery.TryComp(uid.Value, out var physics) &&
                physics.Hard &&
                (physics.CollisionLayer & (int) (CollisionGroup.WallLayer | CollisionGroup.Impassable)) != 0)
            {
                return true;
            }
        }

        return false;
    }

    private void SmoothSnowTiles()
    {
        _toRemove.Clear();
        _toAdd.Clear();

        foreach (var pos in _snowTiles)
        {
            var neighbors = CountSnowNeighbors(pos);
            if (neighbors == 0 && _random.Prob(0.8f))
                _toRemove.Add(pos);
        }

        foreach (var pos in _eligibleTiles)
        {
            if (_snowTiles.Contains(pos))
                continue;

            if (CountSnowNeighbors(pos) == 4)
                _toAdd.Add(pos);
        }

        foreach (var pos in _toRemove)
        {
            _snowTiles.Remove(pos);
        }

        foreach (var pos in _toAdd)
        {
            _snowTiles.Add(pos);
        }
    }

    private int CountSnowNeighbors(Vector2i pos)
    {
        var count = 0;
        if (_snowTiles.Contains(pos + new Vector2i(0, 1)))
            count++;
        if (_snowTiles.Contains(pos + new Vector2i(0, -1)))
            count++;
        if (_snowTiles.Contains(pos + new Vector2i(1, 0)))
            count++;
        if (_snowTiles.Contains(pos + new Vector2i(-1, 0)))
            count++;
        return count;
    }

    private static float SampleFbm(int x, int y, float scale, int seed)
    {
        var n1 = ValueNoise(x * scale, y * scale, seed);
        var n2 = ValueNoise(x * scale * 2.1f, y * scale * 2.1f, seed + 1337);
        return n1 * 0.68f + n2 * 0.32f;
    }

    private static float ValueNoise(float x, float y, int seed)
    {
        var ix = (int) MathF.Floor(x);
        var iy = (int) MathF.Floor(y);
        var fx = x - ix;
        var fy = y - iy;

        var u = fx * fx * (3f - 2f * fx);
        var v = fy * fy * (3f - 2f * fy);

        var v00 = Hash(ix, iy, seed);
        var v10 = Hash(ix + 1, iy, seed);
        var v01 = Hash(ix, iy + 1, seed);
        var v11 = Hash(ix + 1, iy + 1, seed);

        var a = v00 + (v10 - v00) * u;
        var b = v01 + (v11 - v01) * u;
        return a + (b - a) * v;
    }

    private static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            var n = (uint) (x * 374761393 + y * 668265263 + seed * 1442695041);
            n = (n ^ (n >> 13)) * 1274126177u;
            n ^= n >> 16;
            return (n & 0xFFFFu) / 65535f;
        }
    }
}
