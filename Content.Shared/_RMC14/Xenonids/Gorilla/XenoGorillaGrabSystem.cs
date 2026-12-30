using Content.Shared._RMC14.Marines;
using Content.Shared._RMC14.Xenonids.Rest;
using Content.Shared.Construction.Components;
using Content.Shared.DoAfter;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Item;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Popups;
using Content.Shared._RMC14.Sprite;
using Content.Shared.Stunnable;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;

namespace Content.Shared._RMC14.Xenonids.Gorilla;

public sealed partial class XenoGorillaSystem
{
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly SharedRMCSpriteSystem _rmcSprite = default!;
    [Dependency] private readonly SharedVirtualItemSystem _virtualItem = default!;

    private void OnGrab(Entity<XenoGorillaComponent> ent, ref XenoGorillaGrabEvent args)
    {
        if (args.Handled)
            return;

        if (!_net.IsServer || !_mobState.IsAlive(ent) || !_actionBlocker.CanConsciouslyPerformAction(ent.Owner))
            return;

        if (args.Target == ent.Owner)
        {
            if (!TryComp(ent.Owner, out XenoGorillaDashingComponent? dashing) ||
                dashing.GrabArmed || HasComp<XenoGorillaHeldComponent>(ent))
                return;

            if (!_rmcActions.TryUseAction(args))
                return;

            args.Handled = true;
            dashing.GrabArmed = true;
            Dirty(ent.Owner, dashing);
            _popup.PopupEntity("Захват", ent, ent);
            return;
        }

        if (HasComp<MarineComponent>(args.Target))
        {
            _popup.PopupEntity("Захват морпеха происходит автоматически во время Натиска", ent, ent, PopupType.SmallCaution);
            return;
        }

        if (HasComp<XenoGorillaHeldComponent>(ent) ||
            !TryComp(ent.Owner, out HandsComponent? hands) || !_hands.TryGetEmptyHand((ent.Owner, hands), out _))
        {
            _popup.PopupEntity(Loc.GetString("xeno-gorilla-hands-busy"), ent, ent, PopupType.SmallCaution);
            return;
        }

        if (!CanGrab(ent, args.Target))
        {
            if (Exists(args.Target) && !TerminatingOrDeleted(args.Target) &&
                !_transform.GetMapCoordinates(ent.Owner)
                    .InRange(_transform.GetMapCoordinates(args.Target), ent.Comp.GrabRange))
                _popup.PopupEntity("Слишком далеко", ent, ent, PopupType.SmallCaution);
            return;
        }

        args.Handled = true;
        if (!Grab(ent, args.Target, isSmallDrone: HasComp<XenoComponent>(args.Target)))
        {
            args.Handled = false;
            return;
        }

        if (!_rmcActions.TryUseAction(args))
            DropHeld(ent.Owner);
    }

    private bool CanGrab(Entity<XenoGorillaComponent> gorilla, EntityUid target)
    {
        if (target == gorilla.Owner || TerminatingOrDeleted(target) ||
            !TryComp(target, out TransformComponent? targetXform) || targetXform.Anchored ||
            HasComp<XenoGorillaHeldItemComponent>(target) ||
            _containers.IsEntityInContainer(target) ||
            !_transform.GetMapCoordinates(gorilla.Owner).InRange(_transform.GetMapCoordinates(target), gorilla.Comp.GrabRange) ||
            !_interaction.InRangeUnobstructed(gorilla.Owner, target, range: gorilla.Comp.GrabRange))
            return false;

        if (HasComp<MarineComponent>(target))
            return false;

        if (HasComp<ItemComponent>(target))
            return false;

        if (HasComp<XenoComponent>(target))
        {
            if (!gorilla.Comp.AllowGrabSmallDrone || MetaData(target).EntityPrototype?.ID != LesserDroneId)
                return false;

            if (!_mobState.IsAlive(target))
                return false;

            return true;
        }
        else if (HasComp<MobStateComponent>(target))
        {
            return false;
        }

        if (!HasComp<PullableComponent>(target) && !HasComp<AnchorableComponent>(target))
            return false;

        var mass = TryComp<XenoGorillaThrowableComponent>(target, out var throwable) && throwable.MassOverride is { } overrideMass
            ? overrideMass
            : GetEntityWeight(target);
        return mass <= gorilla.Comp.GrabMaxMass;
    }

    private int _nextGrabId;

    private bool Grab(Entity<XenoGorillaComponent> gorilla, EntityUid target, bool marine = false, bool boulder = false, bool isSmallDrone = false)
    {
        if (!_net.IsServer)
            return false;

        // A target already held by another Gorilla (or by this one) must not be stolen/re-parented.
        if (HasComp<XenoGorillaHeldItemComponent>(target))
            return false;

        var originalBodyType = BodyType.Dynamic;
        var originalCanCollide = true;
        var useHand = !marine;
        var temporaryItem = false;
        var physicsModified = false;
        if (useHand && !HasComp<ItemComponent>(target))
        {
            EnsureComp<ItemComponent>(target);
            temporaryItem = true;
        }

        if (useHand)
        {
            if (TryComp(target, out PhysicsComponent? handPhysics))
            {
                originalBodyType = handPhysics.BodyType;
                originalCanCollide = handPhysics.CanCollide;
            }

            if (!_hands.TryPickupAnyHand(gorilla.Owner, target, checkActionBlocker: false, animate: false) ||
                !_hands.IsHolding(gorilla.Owner, target, out _))
            {
                if (temporaryItem)
                    RemComp<ItemComponent>(target);
                return false;
            }

            if (!_virtualItem.TrySpawnVirtualItemInHand(target, gorilla.Owner, out _))
            {
                _hands.TryDrop(gorilla.Owner, target, Transform(gorilla.Owner).Coordinates,
                    checkActionBlocker: false, doDropInteraction: false);
                if (temporaryItem)
                    RemComp<ItemComponent>(target);
                return false;
            }
        }
        else if (TryComp(target, out PhysicsComponent? physics) && !HasComp<MobStateComponent>(target))
        {
            originalBodyType = physics.BodyType;
            originalCanCollide = physics.CanCollide;
            _physics.ResetDynamics(target, physics);
            _physics.SetCanCollide(target, false, body: physics);
            _physics.TrySetBodyType(target, BodyType.KinematicController, body: physics);
            physicsModified = true;
        }

        _pulling.TryStopAllPullsFromAndOn(target);
        _pulling.TryStopAllPullsFromAndOn(gorilla.Owner);

        var heldItem = EnsureComp<XenoGorillaHeldItemComponent>(target);
        heldItem.Holder = gorilla;
        heldItem.OriginalBodyType = originalBodyType;
        heldItem.OriginalCanCollide = originalCanCollide;
        heldItem.PhysicsModified = physicsModified;
        heldItem.InHand = useHand;
        heldItem.TempItem = temporaryItem;
        heldItem.GrabId = ++_nextGrabId;
        Dirty(target, heldItem);

        if (marine)
        {
            _transform.SetParent(target, gorilla.Owner);
            _transform.SetLocalPosition(target, System.Numerics.Vector2.Zero);
            _standing.Down(target, changeCollision: true);
            _actionBlocker.UpdateCanMove(target);
            _rmcSprite.SetRenderOrder(gorilla.Owner, 1);
            RemComp<XenoGorillaGrabImmuneComponent>(target);
        }

        var held = EnsureComp<XenoGorillaHeldComponent>(gorilla.Owner);
        held.Held = target;
        held.IsMarine = marine;
        held.IsSmallDrone = isSmallDrone;
        held.IsBoulder = boulder;
        held.InHand = useHand;
        held.EscapeAt = marine ? _timing.CurTime + gorilla.Comp.MarineGrabMaxDuration : default;
        Dirty(gorilla.Owner, held);
        _movement.RefreshMovementSpeedModifiers(gorilla.Owner);
        return true;
    }

    private void OnDropHeld(Entity<XenoGorillaComponent> ent, ref XenoGorillaDropHeldEvent args)
    {
        DropHeld(ent.Owner);
    }

    private void OnRest(Entity<XenoGorillaComponent> ent, ref XenoRestEvent args)
    {
        if (args.Resting)
            DropHeld(ent.Owner);
    }

    private void OnStunned(Entity<XenoGorillaComponent> ent, ref StunnedEvent args)
    {
        DropHeld(ent.Owner);
    }

    private void OnHeldPreventCollide(Entity<XenoGorillaHeldItemComponent> ent, ref PreventCollideEvent args)
    {
        args.Cancelled = true;
    }

    private void OnHeldTerminating(Entity<XenoGorillaHeldItemComponent> ent, ref EntityTerminatingEvent args)
    {
        if (!TerminatingOrDeleted(ent.Comp.Holder) &&
            TryComp(ent.Comp.Holder, out XenoGorillaHeldComponent? held) &&
            held.Held == ent.Owner)
            DropHeld(ent.Comp.Holder, removeHeldItem: false);
    }

    private void OnGorillaTerminating(Entity<XenoGorillaHeldComponent> ent, ref EntityTerminatingEvent args)
    {
        DropHeld(ent.Owner);
    }

    private void OnHeldMarineMoveInput(Entity<XenoGorillaHeldItemComponent> ent, ref MoveInputEvent args)
    {
        if (!_net.IsServer || !args.HasDirectionalMovement || ent.Comp.InHand ||
            !TryComp(ent.Comp.Holder, out XenoGorillaHeldComponent? held) || !held.IsMarine ||
            !TryComp(ent.Comp.Holder, out XenoGorillaComponent? gorilla))
            return;

        var doAfter = new DoAfterArgs(EntityManager, ent.Owner, gorilla.MarineGrabBreakFreeTime,
            new XenoGorillaBreakFreeDoAfter { GrabId = ent.Comp.GrabId }, ent.Owner)
        {
            BreakOnMove = false,
            RequireCanInteract = false,
            DuplicateCondition = DuplicateConditions.SameEvent,
            BlockDuplicate = true,
            CancelDuplicate = false,
        };

        if (_doAfter.TryStartDoAfter(doAfter, out var doAfterId))
            ent.Comp.BreakFreeDoAfter = doAfterId;
    }

    private void OnBreakFreeDoAfter(Entity<XenoGorillaHeldItemComponent> ent, ref XenoGorillaBreakFreeDoAfter args)
    {
        if (args.Handled || args.Cancelled || !_net.IsServer)
            return;

        args.Handled = true;
        ent.Comp.BreakFreeDoAfter = null;
        if (args.GrabId == ent.Comp.GrabId &&
            TryComp(ent.Comp.Holder, out XenoGorillaHeldComponent? held) && held.Held == ent.Owner)
            DropHeld(ent.Comp.Holder);
    }

    private bool DropHeld(EntityUid gorilla, bool removeHeldItem = true, bool standMarine = true, bool breakBoulder = true)
    {
        if (!_net.IsServer || !TryComp(gorilla, out XenoGorillaHeldComponent? held))
            return false;

        TryComp(gorilla, out XenoGorillaComponent? gorillaComp);
        var gorillaTerminating = TerminatingOrDeleted(gorilla);
        var target = held.Held;
        var targetExists = Exists(target) && !TerminatingOrDeleted(target);

        if (targetExists)
        {
            XenoGorillaHeldItemComponent? heldItem = null;
            TryComp(target, out heldItem);

            // Tie the break-free DoAfter to this specific grab; cancel it on release/re-grab.
            if (heldItem?.BreakFreeDoAfter is { } breakFree)
            {
                heldItem.BreakFreeDoAfter = null;
                _doAfter.Cancel(breakFree);
            }

            if (held.InHand &&
                TryComp(gorilla, out HandsComponent? hands) &&
                _hands.IsHolding((gorilla, hands), target, out _))
            {
                if (!_hands.TryDrop(gorilla, target,
                    targetDropLocation: Transform(gorilla).Coordinates, checkActionBlocker: false,
                    doDropInteraction: false))
                {
                    if (!gorillaTerminating)
                        return false;

                    _transform.AttachToGridOrMap(target);
                }
            }

            _virtualItem.DeleteInHandsMatching(gorilla, target);

            if (held.IsBoulder && breakBoulder)
            {
                if (gorillaComp != null)
                    _audio.PlayPvs(gorillaComp.ThrowDestroySound, target);
                QueueDel(target);
                if (!gorillaTerminating)
                {
                    RemComp<XenoGorillaHeldComponent>(gorilla);
                    if (gorillaComp != null)
                    {
                        gorillaComp.Throwing = false;
                        gorillaComp.ThrowTarget = null;
                    }
                    _movement.RefreshMovementSpeedModifiers(gorilla);
                }
                return true;
            }

            if (held.IsMarine)
            {
                var targetXform = Transform(target);
                var wasParented = targetXform.ParentUid == gorilla;
                if (wasParented)
                {
                    _transform.AttachToGridOrMap(target);
                    if (standMarine)
                    {
                        _standing.Stand(target);
                        _actionBlocker.UpdateCanMove(target);
                    }
                }

                if (wasParented)
                {
                    var immune = EnsureComp<XenoGorillaGrabImmuneComponent>(target);
                    immune.ExpiresAt = _timing.CurTime +
                        (gorillaComp?.MarineGrabImmunity ?? TimeSpan.FromSeconds(2));
                }

                if (!gorillaTerminating)
                    _rmcSprite.SetRenderOrder(gorilla, 0);
            }

            if (heldItem != null && heldItem.Holder == gorilla)
            {
                if (heldItem.PhysicsModified && TryComp(target, out PhysicsComponent? physics))
                {
                    _physics.SetCanCollide(target, heldItem.OriginalCanCollide, body: physics);
                    if (!HasComp<MobStateComponent>(target))
                        _physics.TrySetBodyType(target, heldItem.OriginalBodyType, body: physics);
                }

                if (removeHeldItem)
                    RemComp<XenoGorillaHeldItemComponent>(target);

                if (heldItem.TempItem)
                    RemComp<ItemComponent>(target);
            }
        }
        else
        {
            _virtualItem.DeleteInHandsMatching(gorilla, target);
            if (held.IsMarine && !gorillaTerminating)
                _rmcSprite.SetRenderOrder(gorilla, 0);
        }

        if (!gorillaTerminating)
        {
            RemComp<XenoGorillaHeldComponent>(gorilla);
            if (gorillaComp != null)
            {
                gorillaComp.Throwing = false;
                gorillaComp.ThrowTarget = null;
            }
            _movement.RefreshMovementSpeedModifiers(gorilla);
        }
        return true;
    }
}
