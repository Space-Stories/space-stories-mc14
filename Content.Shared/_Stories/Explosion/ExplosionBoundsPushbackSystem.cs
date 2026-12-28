using System.Numerics;
using Content.Shared.ActionBlocker;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Systems;
using Content.Shared.Physics;
using Content.Shared.Throwing;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Controllers;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;

namespace Content.Shared._Stories.Explosion;

public sealed class ExplosionBoundsPushbackSystem : VirtualController
{
    [Dependency] private readonly ActionBlockerSystem _blocker = default!;
    [Dependency] private readonly SharedMapSystem _map = default!;
    [Dependency] private readonly SharedPhysicsSystem _physics = default!;
    [Dependency] private readonly ThrownItemSystem _thrownItem = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    private const int BlockMask = (int)(CollisionGroup.Impassable | CollisionGroup.HighImpassable);

    private EntityQuery<FixturesComponent> _fixturesQuery;
    private EntityQuery<MapGridComponent> _gridQuery;
    private EntityQuery<PhysicsComponent> _physicsQuery;

    private readonly List<EntityUid> _finished = new();

    public override void Initialize()
    {
        base.Initialize();

        UpdatesAfter.Add(typeof(SharedMoverController));

        _fixturesQuery = GetEntityQuery<FixturesComponent>();
        _gridQuery = GetEntityQuery<MapGridComponent>();
        _physicsQuery = GetEntityQuery<PhysicsComponent>();

        SubscribeLocalEvent<ExplosionBoundsPushbackComponent, PreventCollideEvent>(OnPreventCollide);
        SubscribeLocalEvent<ExplosionBoundsPushbackComponent, StopThrowEvent>(OnStopThrow);
        SubscribeLocalEvent<ExplosionBoundsPushbackComponent, UpdateCanMoveEvent>(OnUpdateCanMove);
        SubscribeLocalEvent<ExplosionBoundsPushbackComponent, TileFrictionEvent>(OnTileFriction);
    }

    public void TrackExplosionThrow(EntityUid uid, TransformComponent xform, Vector2 originWorldPosition)
    {
        if (!TryComp(uid, out ExplosionBoundsPushbackComponent? comp))
        {
            if (IsOutOfBounds(xform))
                return;

            comp = AddComp<ExplosionBoundsPushbackComponent>(uid);
            comp.OriginWorldPosition = originWorldPosition;
        }

        comp.EndTime = _timing.CurTime + TimeSpan.FromSeconds(3);
        Dirty(uid, comp);
    }

    public override void UpdateBeforeSolve(bool prediction, float frameTime)
    {
        base.UpdateBeforeSolve(prediction, frameTime);

        if (prediction)
            return;

        _finished.Clear();
        var curTime = _timing.CurTime;
        var query = EntityQueryEnumerator<ExplosionBoundsPushbackComponent, PhysicsComponent, TransformComponent>();

        while (query.MoveNext(out var uid, out var comp, out var physics, out var xform))
        {
            var outOfBounds = IsOutOfBounds(xform);

            if (!comp.PushingBack && outOfBounds)
            {
                comp.PushingBack = true;
                comp.EndTime = curTime + TimeSpan.FromSeconds(2);
                Dirty(uid, comp);
                _blocker.UpdateCanMove(uid);

                if (TryComp<ThrownItemComponent>(uid, out var thrown))
                    _thrownItem.StopThrow(uid, thrown);
            }

            if (comp.PushingBack)
            {
                var currentPos = _transform.GetWorldPosition(xform);
                var diff = comp.OriginWorldPosition - currentPos;
                var distance = diff.Length();

                if (!outOfBounds && distance <= 0.35f || distance <= 0.1f || curTime >= comp.EndTime)
                {
                    _physics.SetLinearVelocity(uid, Vector2.Zero, body: physics);
                    if (outOfBounds)
                        _transform.SetWorldPosition(uid, comp.OriginWorldPosition);
                    _finished.Add(uid);
                    continue;
                }

                var speed = MathF.Min(comp.Speed, distance / MathF.Max(frameTime, 0.001f));
                _physics.SetLinearVelocity(uid, (diff / distance) * speed, body: physics);
                _physics.WakeBody(uid, body: physics);
            }
            else if (curTime >= comp.EndTime)
            {
                _finished.Add(uid);
            }
        }

        foreach (var uid in _finished)
        {
            RemComp<ExplosionBoundsPushbackComponent>(uid);
            _blocker.UpdateCanMove(uid);
        }
    }

    public bool IsOutOfBounds(TransformComponent xform)
    {
        if (xform.GridUid is not { } gridUid || !_gridQuery.TryComp(gridUid, out var grid))
            return true;

        var indices = _map.TileIndicesFor(gridUid, grid, xform.Coordinates);
        if (!_map.TryGetTileRef(gridUid, grid, indices, out var tileRef) || tileRef.Tile.IsEmpty)
            return true;

        var anchored = _map.GetAnchoredEntitiesEnumerator(gridUid, grid, indices);
        while (anchored.MoveNext(out var ent))
        {
            if (!_physicsQuery.TryComp(ent, out var entPhysics) || !entPhysics.CanCollide)
                continue;

            if (!_fixturesQuery.TryComp(ent, out var fixtures))
                continue;

            foreach (var fixture in fixtures.Fixtures.Values)
            {
                if (fixture.Hard && (fixture.CollisionLayer & BlockMask) != 0)
                    return true;
            }
        }

        return false;
    }

    private void OnPreventCollide(Entity<ExplosionBoundsPushbackComponent> ent, ref PreventCollideEvent args)
    {
        if (ent.Comp.PushingBack && args.OurFixture.Hard && args.OtherFixture.Hard)
            args.Cancelled = true;
    }

    private void OnStopThrow(Entity<ExplosionBoundsPushbackComponent> ent, ref StopThrowEvent args)
    {
        if (!ent.Comp.PushingBack && !IsOutOfBounds(Transform(ent)))
            RemCompDeferred<ExplosionBoundsPushbackComponent>(ent);
    }

    private void OnUpdateCanMove(Entity<ExplosionBoundsPushbackComponent> ent, ref UpdateCanMoveEvent args)
    {
        if (ent.Comp.PushingBack)
            args.Cancel();
    }

    private void OnTileFriction(Entity<ExplosionBoundsPushbackComponent> ent, ref TileFrictionEvent args)
    {
        if (ent.Comp.PushingBack)
            args.Modifier = 0f;
    }
}
