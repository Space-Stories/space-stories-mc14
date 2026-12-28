using System.Numerics;
using Content.Shared._RMC14.Scoping;
using Content.Shared._Stories.GhostSpectate;
using Content.Shared.Follower;
using Content.Shared.Follower.Components;
using Content.Shared.Ghost;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Systems;
using Robust.Server.GameObjects;
using Robust.Server.GameStates;
using Robust.Shared.Player;

namespace Content.Server._Stories.GhostSpectate;

public sealed class GhostSpectateSystem : SharedGhostSpectateSystem
{
    [Dependency] private readonly SharedContentEyeSystem _contentEye = default!;
    [Dependency] private readonly SharedEyeSystem _eye = default!;
    [Dependency] private readonly FollowerSystem _follower = default!;
    [Dependency] private readonly SharedScopeSystem _scope = default!;
    [Dependency] private readonly ViewSubscriberSystem _viewSubscriber = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GhostSpectateComponent, ExpandPvsEvent>(OnExpandPvs);
        SubscribeLocalEvent<GhostSpectateComponent, MoveInputEvent>(OnMoveInput);
        SubscribeLocalEvent<GhostSpectateComponent, StoppedFollowingEntityEvent>(OnStoppedFollowing);
        SubscribeLocalEvent<GhostSpectateComponent, PlayerDetachedEvent>(OnPlayerDetached);
        SubscribeLocalEvent<GhostSpectateComponent, ComponentShutdown>(OnSpectateShutdown);
    }

    private void OnMoveInput(Entity<GhostSpectateComponent> ent, ref MoveInputEvent args)
    {
        if (args.HasDirectionalMovement)
            StopSpectating(ent.Owner);
    }

    private void OnExpandPvs(Entity<GhostSpectateComponent> ent, ref ExpandPvsEvent args)
    {
        if (ent.Comp.Target is { } target && Exists(target) && !TerminatingOrDeleted(target))
        {
            args.RecursiveEntities ??= [];
            args.RecursiveEntities.Add(target);
        }
    }

    private void OnStoppedFollowing(Entity<GhostSpectateComponent> ent, ref StoppedFollowingEntityEvent args)
    {
        StopSpectating(ent.Owner);
    }

    private void OnPlayerDetached(Entity<GhostSpectateComponent> ent, ref PlayerDetachedEvent args)
    {
        StopSpectating(ent.Owner);
    }

    private void OnSpectateShutdown(Entity<GhostSpectateComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent.Owner))
            return;

        if (ent.Comp.SubscribedRelay is { } relay &&
            Exists(relay) &&
            TryComp<ActorComponent>(ent.Owner, out var actor))
        {
            _viewSubscriber.RemoveViewSubscriber(relay, actor.PlayerSession);
        }

        SetSubscribedRelay(ent.Comp, null);

        if (TryComp<EyeComponent>(ent.Owner, out var eye))
        {
            _eye.SetTarget(ent.Owner, null, eye);
            _eye.SetDrawFov(ent.Owner, ent.Comp.PreviousDrawFov, eye);
            _eye.SetDrawLight((ent.Owner, eye), ent.Comp.PreviousDrawLight);
            _eye.SetOffset(ent.Owner, Vector2.Zero, eye);
        }

        _contentEye.SetZoom(ent.Owner, ent.Comp.PreviousTargetZoom, true);
        _eye.RefreshVisibilityMask(ent.Owner);
    }

    public override void StartSpectating(EntityUid ghost, EntityUid target)
    {
        if (!HasComp<GhostComponent>(ghost) ||
            TerminatingOrDeleted(ghost) ||
            !Exists(target) ||
            TerminatingOrDeleted(target) ||
            ghost == target ||
            HasComp<GhostComponent>(target) ||
            !HasComp<MobStateComponent>(target))
        {
            return;
        }

        if (TryComp<FollowerComponent>(ghost, out var existingFollower))
            _follower.StopFollowingEntity(ghost, existingFollower.Following);

        if (HasComp<GhostSpectateComponent>(ghost))
            RemComp<GhostSpectateComponent>(ghost);

        var comp = AddComp<GhostSpectateComponent>(ghost);
        if (TryComp<EyeComponent>(ghost, out var ghostEye))
            SetPreviousEyeState(comp, ghostEye.DrawFov, ghostEye.DrawLight);

        if (TryComp<ContentEyeComponent>(ghost, out var ghostContentEye))
            SetPreviousTargetZoom(comp, ghostContentEye.TargetZoom);

        _follower.StartFollowingEntity(ghost, target);
        if (!TryComp<FollowerComponent>(ghost, out var newFollower) || newFollower.Following != target)
        {
            StopSpectating(ghost);
            return;
        }

        SetSpectateTarget(ghost, comp, target);
        _eye.SetTarget(ghost, target);

        if (TryComp<EyeComponent>(target, out var targetEye))
        {
            _eye.SetDrawFov(ghost, targetEye.DrawFov);
            _eye.SetDrawLight(ghost, targetEye.DrawLight);
            _eye.SetOffset(ghost, targetEye.Offset);
        }

        if (TryComp<ContentEyeComponent>(target, out var targetContentEye))
            _contentEye.SetZoom(ghost, targetContentEye.TargetZoom, true);

        UpdateRelaySubscription(ghost, comp, target);
        _eye.RefreshVisibilityMask(ghost);
    }

    public override void StopSpectating(EntityUid ghost)
    {
        if (TryComp<FollowerComponent>(ghost, out var follower))
            _follower.StopFollowingEntity(ghost, follower.Following);

        if (!HasComp<GhostSpectateComponent>(ghost))
        {
            if (TryComp<EyeComponent>(ghost, out var eye) && eye.Target != null)
            {
                _eye.SetTarget(ghost, null, eye);
                _eye.RefreshVisibilityMask(ghost);
            }
            return;
        }

        RemComp<GhostSpectateComponent>(ghost);
    }

    private void UpdateRelaySubscription(EntityUid ghost, GhostSpectateComponent comp, EntityUid target)
    {
        _scope.TryGetScopeRelay(target, out var targetRelay);
        if (comp.SubscribedRelay == targetRelay)
            return;

        if (TryComp<ActorComponent>(ghost, out var actor))
        {
            if (comp.SubscribedRelay is { } oldRelay && Exists(oldRelay))
                _viewSubscriber.RemoveViewSubscriber(oldRelay, actor.PlayerSession);

            if (targetRelay is { } newRelay && Exists(newRelay))
                _viewSubscriber.AddViewSubscriber(newRelay, actor.PlayerSession);
        }

        SetSubscribedRelay(comp, targetRelay);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<GhostSpectateComponent, EyeComponent>();
        while (query.MoveNext(out var uid, out var comp, out var eye))
        {
            if (comp.Target is not { } target ||
                !Exists(target) ||
                TerminatingOrDeleted(target) ||
                !TryComp<FollowerComponent>(uid, out var follower) ||
                follower.Following != target)
            {
                StopSpectating(uid);
                continue;
            }

            if (TryComp<EyeComponent>(target, out var targetEye))
            {
                if (eye.DrawFov != targetEye.DrawFov)
                    _eye.SetDrawFov(uid, targetEye.DrawFov, eye);

                if (eye.DrawLight != targetEye.DrawLight)
                    _eye.SetDrawLight((uid, eye), targetEye.DrawLight);

                if (eye.Offset != targetEye.Offset)
                    _eye.SetOffset(uid, targetEye.Offset, eye);
            }

            if (TryComp<ContentEyeComponent>(target, out var targetContentEye) &&
                TryComp<ContentEyeComponent>(uid, out var ghostContentEye) &&
                ghostContentEye.TargetZoom != targetContentEye.TargetZoom)
            {
                _contentEye.SetZoom(uid, targetContentEye.TargetZoom, true);
            }

            UpdateRelaySubscription(uid, comp, target);
        }
    }
}
