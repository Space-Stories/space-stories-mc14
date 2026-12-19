using Content.Shared.Actions;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Hunter.FalconComponent;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.ActionBlocker;
using Content.Shared._RMC14.Actions;
using Content.Shared._Stories.Hunter.Bracer;
using Content.Shared.Interaction.Components;
using Content.Shared.Interaction.Events;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Player;
using Content.Shared.Hands.Components;

namespace Content.Shared._Stories.Hunter.Falcon;

public sealed class FalconSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private readonly BracerSystem _bracer = default!;
    [Dependency] private readonly SharedActionsSystem _actions = default!;
    [Dependency] private readonly SharedContainerSystem _containers = default!;
    [Dependency] private readonly SharedEyeSystem _eye = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly SharedInteractionSystem _interaction = default!;
    [Dependency] private readonly InventorySystem _inventory = default!;
    [Dependency] private readonly SharedMoverController _mover = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private SharedRMCActionsSystem _rmcActions = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<FalconDroneComponent, UseInHandEvent>(OnFalconDroneUse);
        SubscribeLocalEvent<FalconDroneComponent, GetItemActionsEvent>(OnFalconDroneGetItemActions);

        SubscribeLocalEvent<FalconDroneComponent, FalconControlActionEvent>(OnFalconControl);
        SubscribeLocalEvent<FalconDroneComponent, FalconRecallActionEvent>(OnFalconRecall);

        SubscribeLocalEvent<MobStateChangedEvent>(OnAnyMobStateChanged);
        SubscribeLocalEvent<GetFalconDroneByControllerEvent>(OnGetFalconDroneByController);

        SubscribeLocalEvent<FalconDroneComponent, EntityTerminatingEvent>(OnDroneTerminating);
    }
    private void OnFalconDroneUse(Entity<FalconDroneComponent> drone, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        if (!_bracer.IsHunterWithBracer(args.User, out var bracer)
            || !_bracer.IsAuthorized(args.User, bracer.Value.Comp))
            return;

        args.Handled = true;
        TryToggleFalconControl(drone, args.User);
    }

    private void OnFalconDroneGetItemActions(Entity<FalconDroneComponent> drone, ref GetItemActionsEvent args)
    {
        if (args.InHands)
            return;

        _actions.AddAction(args.User, ref drone.Comp.RecallAction, drone.Comp.RecallActionId, drone.Owner);

        if (args.SlotFlags != null && (args.SlotFlags.Value & SlotFlags.EARS) != 0)
        {
            _actions.AddAction(args.User, ref drone.Comp.ControlAction, drone.Comp.ControlActionId, drone.Owner);
        }
    }
    private void OnFalconControl(Entity<FalconDroneComponent> drone, ref FalconControlActionEvent args)
    {
        if (args.Handled || !_rmcActions.TryUseAction(args))
            return;

        if (!_bracer.IsHunterWithBracer(args.Performer, out var bracer)
            || !_bracer.IsAuthorized(args.Performer, bracer.Value.Comp))
            return;

        args.Handled = true;
        TryToggleFalconControl(drone, args.Performer);
    }
    private void TryToggleFalconControl(Entity<FalconDroneComponent> drone, EntityUid user)
    {
        if (!_actionBlocker.CanConsciouslyPerformAction(user))
            return;

        if (drone.Comp.Controller == user)
        {
            ReturnDrone(drone);
            return;
        }

        if (!_bracer.IsHunterWithBracer(user, out var bracer)
            || !_bracer.IsAuthorized(user, bracer.Value.Comp))
            return;

        DeployFalconDrone(drone, user);
    }

    private void OnFalconRecall(Entity<FalconDroneComponent> drone, ref FalconRecallActionEvent args)
    {
        if (args.Handled || !_rmcActions.TryUseAction(args))
            return;

        if (!_bracer.IsHunterWithBracer(args.Performer, out var bracer)
            || !_bracer.IsAuthorized(args.Performer, bracer.Value.Comp))
            return;

        args.Handled = true;

        if (drone.Comp.Controller == args.Performer)
        {
            ReturnDrone(drone);
            _popup.PopupEntity(Loc.GetString("stories-falcon-drone-recalled"), args.Performer, args.Performer);
        }
    }

    private void DeployFalconDrone(Entity<FalconDroneComponent> drone, EntityUid user)
    {
        EntityUid? previousEyeTarget = user;
        if (TryComp<EyeComponent>(user, out var eye))
            previousEyeTarget = eye.Target ?? user;

        var deployed = drone.Owner;

        // Store the original slot so we can return the drone to it
        drone.Comp.OriginalSlot = FindDroneSlot(user, deployed);

        _transform.AttachToGridOrMap(deployed);

        drone.Comp.Controller = user;
        drone.Comp.PreviousEyeTarget = previousEyeTarget;
        drone.Comp.OriginalController = user;

        EnsureComp<InputMoverComponent>(deployed);
        _mover.SetRelay(user, deployed);
        var interactionRelay = EnsureComp<InteractionRelayComponent>(user);
        _interaction.SetRelay(user, deployed, interactionRelay);

        if (eye != null && TryComp<ActorComponent>(user, out var actor) && actor.PlayerSession != null)
            _eye.SetTarget(user, deployed, eye);

        // Add Control and Recall actions to the user so they persist after deployment
        _actions.AddAction(user, ref drone.Comp.ControlAction, drone.Comp.ControlActionId, drone.Owner);
        _actions.AddAction(user, ref drone.Comp.RecallAction, drone.Comp.RecallActionId, drone.Owner);

        _popup.PopupEntity(Loc.GetString("stories-falcon-drone-deployed"), user, user);
    }

    private string? FindDroneSlot(EntityUid user, EntityUid drone)
    {
        if (!_inventory.TryGetSlots(user, out var slotDefs))
            return null;

        for (var i = 0; i < slotDefs.Length; i++)
        {
            if (_containers.TryGetContainer(user, slotDefs[i].Name, out var container) && container is ContainerSlot cs)
            {
                if (cs.ContainedEntity == drone)
                    return slotDefs[i].Name;
            }
        }

        // Check if the drone is in the user's hand
        if (TryComp<HandsComponent>(user, out var hands))
        {
            if (_hands.GetActiveItem((user, hands)) == drone)
                return "hand";
        }

        return null;
    }
    private void ReturnDrone(Entity<FalconDroneComponent> drone)
    {
        var user = drone.Comp.Controller;
        var deployed = drone.Owner;

        if (!user.IsValid())
            return;

        if (drone.Comp.PreviousEyeTarget.HasValue)
        {
            if (TryComp<EyeComponent>(user, out var eye))
                _eye.SetTarget(user, drone.Comp.PreviousEyeTarget.Value, eye);
        }

        // Remove movement relay from the user — the OnRelayShutdown handler will clean up the target on the drone
        if (TryComp<RelayInputMoverComponent>(user, out _))
            RemComp<RelayInputMoverComponent>(user);

        if (TryComp<InputMoverComponent>(deployed, out _))
            RemComp<InputMoverComponent>(deployed);
        if (TryComp<InteractionRelayComponent>(user, out _))
            RemComp<InteractionRelayComponent>(user);

        // Remove Control and Recall actions from the user
        if (drone.Comp.ControlAction.HasValue)
            _actions.RemoveAction((user, null), (drone.Comp.ControlAction.Value, null));
        if (drone.Comp.RecallAction.HasValue)
            _actions.RemoveAction((user, null), (drone.Comp.RecallAction.Value, null));

        // Return the drone to its original slot (with fallbacks)
        ReturnToSlot(drone);

        drone.Comp.Controller = EntityUid.Invalid;
        drone.Comp.PreviousEyeTarget = null;
        drone.Comp.OriginalSlot = null;
        drone.Comp.OriginalController = null;
    }

    private void ReturnToSlot(Entity<FalconDroneComponent> drone)
    {
        var controller = drone.Comp.OriginalController;
        if (!controller.HasValue || !controller.Value.IsValid())
        {
            _transform.AttachToGridOrMap(drone.Owner);
            return;
        }

        var user = controller.Value;

        // If the drone was in the hand, try to return it there
        if (drone.Comp.OriginalSlot == "hand")
        {
            if (_hands.TryPickupAnyHand(user, drone.Owner))
                return;
        }
        else if (!string.IsNullOrEmpty(drone.Comp.OriginalSlot))
        {
            // Try the original slot first
            if (_inventory.TryGetSlotContainer(user, drone.Comp.OriginalSlot, out var containerSlot, out _) &&
                _containers.TryGetContainer(user, drone.Comp.OriginalSlot, out var container) &&
                _containers.CanInsert(drone.Owner, container))
            {
                _containers.Insert(drone.Owner, containerSlot);
                return;
            }

            // Fallback: try to return to an empty ear slot
            if (_inventory.TryGetSlotContainer(user, "ears", out var earsContainer, out _) &&
                _containers.TryGetContainer(user, "ears", out var earsCont) &&
                _containers.CanInsert(drone.Owner, earsCont))
            {
                _containers.Insert(drone.Owner, earsContainer);
                return;
            }

            // Fallback: try to put it in the hand
            if (_hands.TryPickupAnyHand(user, drone.Owner))
                return;
        }
        else
        {
            // No original slot recorded — try ears first, then hand, then grid
            if (_inventory.TryGetSlotContainer(user, "ears", out var earsContainer, out _) &&
                _containers.TryGetContainer(user, "ears", out var earsCont) &&
                _containers.CanInsert(drone.Owner, earsCont))
            {
                _containers.Insert(drone.Owner, earsContainer);
                return;
            }

            if (_hands.TryPickupAnyHand(user, drone.Owner))
                return;
        }

        _transform.AttachToGridOrMap(drone.Owner);
    }
    private void OnAnyMobStateChanged(MobStateChangedEvent args)
    {
        var uid = args.Target;

        if (TryComp<MobStateComponent>(uid, out var mobStateComp) && mobStateComp.CurrentState == MobState.Dead)
        {
            // Check if this entity is controlling any drone
            var ev = new GetFalconDroneByControllerEvent(uid);
            RaiseLocalEvent(ev);

            if (ev.Drone.IsValid())
            {
                ReturnDrone((ev.Drone, Comp<FalconDroneComponent>(ev.Drone)));
            }
        }
    }

    private void OnGetFalconDroneByController(GetFalconDroneByControllerEvent args)
    {
        var query = EntityQueryEnumerator<FalconDroneComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Controller == args.Controller)
            {
                args.Drone = uid;
                return;
            }
        }
    }
    private void OnDroneTerminating(Entity<FalconDroneComponent> drone, ref EntityTerminatingEvent args)
    {
        var controller = drone.Comp.Controller;

        // Full cleanup of control components from the controller
        if (controller.IsValid())
        {
            if (drone.Comp.PreviousEyeTarget.HasValue)
            {
                if (TryComp<EyeComponent>(controller, out var eye))
                    _eye.SetTarget(controller, drone.Comp.PreviousEyeTarget.Value, eye);
            }

            // Remove movement relay from the controller
            if (TryComp<RelayInputMoverComponent>(controller, out _))
                RemComp<RelayInputMoverComponent>(controller);

            // Remove interaction relay from the controller
            if (TryComp<InteractionRelayComponent>(controller, out _))
                RemComp<InteractionRelayComponent>(controller);

            // Remove Control and Recall actions from the controller
            if (drone.Comp.ControlAction.HasValue)
                _actions.RemoveAction((controller, null), (drone.Comp.ControlAction.Value, null));
            if (drone.Comp.RecallAction.HasValue)
                _actions.RemoveAction((controller, null), (drone.Comp.RecallAction.Value, null));
        }

        drone.Comp.Controller = EntityUid.Invalid;
        drone.Comp.OriginalController = null;
    }
}
