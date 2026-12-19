using Content.Shared._Stories.ZLevels;
using Content.Shared._Stories.ZLevels.Core.Components;
using Content.Shared._Stories.ZLevels.Core.EntitySystems;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Tag;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._Stories.ZLevels;

public sealed class STOceanDeathSystem : EntitySystem
{
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly SharedMapSystem _map = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly TagSystem _tag = default!;
    [Dependency] private readonly ITileDefinitionManager _tileDef = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    private EntityQuery<MapGridComponent> _gridQuery;
    private EntityQuery<ZLevelHighGroundComponent> _highGroundQuery;
    private EntityQuery<MobStateComponent> _mobStateQuery;
    private EntityQuery<STOceanDeathMapComponent> _oceanMapQuery;

    private static readonly ProtoId<TagPrototype> CatwalkTag = "Catwalk";
    private static readonly DamageSpecifier LethalOceanDamage = new()
    {
        DamageDict =
        {
            ["Blunt"] = 5000,
        },
    };

    public override void Initialize()
    {
        base.Initialize();

        _gridQuery = GetEntityQuery<MapGridComponent>();
        _highGroundQuery = GetEntityQuery<ZLevelHighGroundComponent>();
        _mobStateQuery = GetEntityQuery<MobStateComponent>();
        _oceanMapQuery = GetEntityQuery<STOceanDeathMapComponent>();

        SubscribeLocalEvent<MobThresholdsComponent, MoveEvent>(OnMobMove);
        SubscribeLocalEvent<MobThresholdsComponent, ZLevelMapMoveEvent>(OnMobZLevelMove);
    }

    private void OnMobMove(Entity<MobThresholdsComponent> ent, ref MoveEvent args)
    {
        CheckOceanDeath(ent.Owner);
    }

    private void OnMobZLevelMove(Entity<MobThresholdsComponent> ent, ref ZLevelMapMoveEvent args)
    {
        CheckOceanDeath(ent.Owner);
    }

    private void CheckOceanDeath(EntityUid mob)
    {
        var xform = Transform(mob);
        if (xform.MapUid is not { } mapUid || !_oceanMapQuery.TryComp(mapUid, out var oceanMap))
            return;

        if (!_mobStateQuery.TryComp(mob, out var mobState) || _mobState.IsDead(mob, mobState))
            return;

        if (xform.GridUid is not { } gridUid || !_gridQuery.TryComp(gridUid, out var grid))
            return;

        var worldPos = _transform.GetWorldPosition(xform);
        if (!_map.TryGetTileRef(gridUid, grid, worldPos, out var tileRef) || tileRef.Tile.IsEmpty)
            return;

        if (_tileDef[tileRef.Tile.TypeId].ID != oceanMap.OceanTileId)
            return;

        var anchored = _map.GetAnchoredEntitiesEnumerator(gridUid, grid, tileRef.GridIndices);
        while (anchored.MoveNext(out var uid))
        {
            if (uid is not { } anchoredUid)
                continue;

            if (_highGroundQuery.HasComp(anchoredUid) || _tag.HasTag(anchoredUid, CatwalkTag))
                return;
        }

        _damageable.TryChangeDamage(mob, LethalOceanDamage, ignoreResistances: true);
    }
}
