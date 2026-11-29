using Content.Shared._RMC14.Vehicle;
using Content.Shared._RMC14.Vehicle.Viewport;
using Content.Shared.Interaction;
using Content.Shared.Movement.Events;
using Content.Shared.Verbs;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Server._RMC14.Vehicle.Viewport;

public sealed class VehicleViewportSystem : EntitySystem
{
    private static readonly EntProtoId VehiclePeekAnchor = "VehiclePeekAnchor";

    [Dependency] private readonly SharedEyeSystem _eye = default!;
    [Dependency] private readonly SharedInteractionSystem _interaction = default!;
    [Dependency] private readonly INetManager _net = default!;
    [Dependency] private readonly VehicleSystem _vehicles = default!;
    [Dependency] private readonly VehicleViewToggleSystem _viewToggle = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<VehicleViewportComponent, ActivateInWorldEvent>(OnActivate);
        SubscribeLocalEvent<VehicleViewportComponent, InteractHandEvent>(OnInteractHand);
        SubscribeLocalEvent<VehicleViewportComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<VehicleEnterComponent, GetVerbsEvent<AlternativeVerb>>(OnVehicleEnterVerbs);
        SubscribeLocalEvent<VehicleViewportUserComponent, MoveInputEvent>(OnUserMove);
        SubscribeLocalEvent<VehicleViewportUserComponent, MoveEvent>(OnUserMoved);
        // Stories-VehicleViewport-Start
        SubscribeLocalEvent<VehicleViewportUserComponent, ComponentShutdown>(OnUserShutdown);
        // Stories-VehicleViewport-End
    }

    // Stories-VehicleViewport-Start
    private void OnUserShutdown(Entity<VehicleViewportUserComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.PeekTarget is { } peekTarget && Exists(peekTarget))
            QueueDel(peekTarget);

        ent.Comp.PeekTarget = null;
    }
    // Stories-VehicleViewport-End

    private void OnActivate(Entity<VehicleViewportComponent> ent, ref ActivateInWorldEvent args)
    {
        if (_net.IsClient || args.Handled)
            return;

        if (!_vehicles.TryGetVehicleFromInterior(ent.Owner, out var vehicle) || vehicle is null)
            return;

        if (ToggleViewport(args.User, vehicle.Value, ent.Owner))
            args.Handled = true;
    }

    private void OnUserMove(Entity<VehicleViewportUserComponent> ent, ref MoveInputEvent args)
    {
        if (_net.IsClient || !args.HasDirectionalMovement)
            return;

        CloseViewport(ent.Owner, ent.Comp);
    }

    private void OnUserMoved(Entity<VehicleViewportUserComponent> ent, ref MoveEvent args)
    {
        // Stories-VehicleViewport-Start
        if (_net.IsClient || ent.Comp.Source is not { } source)
            return;

        if (!TerminatingOrDeleted(source) && _interaction.InRangeUnobstructed(ent.Owner, source))
            return;
        // Stories-VehicleViewport-End

        CloseViewport(ent.Owner, ent.Comp);
    }

    private void OnInteractUsing(Entity<VehicleViewportComponent> ent, ref InteractUsingEvent args)
    {
        if (_net.IsClient || args.Handled)
            return;

        if (!_vehicles.TryGetVehicleFromInterior(ent.Owner, out var vehicle) || vehicle is null)
            return;

        if (ToggleViewport(args.User, vehicle.Value, ent.Owner))
            args.Handled = true;
    }

    private void OnInteractHand(Entity<VehicleViewportComponent> ent, ref InteractHandEvent args)
    {
        if (_net.IsClient || args.Handled)
            return;

        if (!_vehicles.TryGetVehicleFromInterior(ent.Owner, out var vehicle) || vehicle is null)
            return;

        if (ToggleViewport(args.User, vehicle.Value, ent.Owner))
            args.Handled = true;
    }

    private void OnVehicleEnterVerbs(Entity<VehicleEnterComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (_net.IsClient ||
            !args.CanInteract ||
            !args.CanAccess ||
            args.Using != null ||
            !_vehicles.TryFindEntryPoint(ent.Owner, args.User, out var entryIndex))
        {
            return;
        }

        var user = args.User;
        var vehicle = ent.Owner;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("rmc-vehicle-look-inside"),
            Act = () => ToggleInteriorPeek(user, vehicle, entryIndex),
        });
    }

    private bool ToggleViewport(EntityUid user, EntityUid vehicle, EntityUid source)
    {
        if (TryComp(user, out VehicleViewportUserComponent? existing))
        {
            CloseViewport(user, existing);
            return true;
        }

        var userState = EnsureComp<VehicleViewportUserComponent>(user);
        // Stories-VehicleViewport-Start
        if (TryComp(user, out EyeComponent? newEye))
            userState.PreviousTarget = newEye.Target is { } prev && !TerminatingOrDeleted(prev) ? prev : null;
        // Stories-VehicleViewport-End
        userState.Source = source;

        var watching = EnsureComp<VehicleWatchingComponent>(user);
        watching.Watching = vehicle;
        Dirty(user, watching);

        _eye.SetTarget(user, vehicle);
        _viewToggle.EnableViewToggle(user, vehicle, source, userState.PreviousTarget, isOutside: true);
        return true;
    }

    private bool ToggleInteriorPeek(EntityUid user, EntityUid vehicle, int entryIndex)
    {
        if (TryComp(user, out VehicleViewportUserComponent? existing))
        {
            if (existing.Source == vehicle)
            {
                CloseViewport(user, existing);
                return true;
            }

            // Stories-VehicleViewport-Start
            CloseViewport(user, existing, removeComponents: false);
            // Stories-VehicleViewport-End
        }

        if (!_vehicles.TryGetInteriorEntryCoordinates(vehicle, entryIndex, out var peekCoords))
            return false;

        var userState = EnsureComp<VehicleViewportUserComponent>(user);
        // Stories-VehicleViewport-Start
        if (TryComp(user, out EyeComponent? eye))
            userState.PreviousTarget = eye.Target is { } prev && !TerminatingOrDeleted(prev) ? prev : null;
        // Stories-VehicleViewport-End
        userState.Source = vehicle;
        userState.PeekTarget = Spawn(VehiclePeekAnchor, peekCoords);

        var watching = EnsureComp<VehicleWatchingComponent>(user);
        watching.Watching = vehicle;
        Dirty(user, watching);

        _eye.SetTarget(user, userState.PeekTarget);
        Dirty(user, userState);
        return true;
    }

    // Stories-VehicleViewport-Start
    private void CloseViewport(EntityUid user, VehicleViewportUserComponent? state = null, bool removeComponents = true)
    {
        state ??= CompOrNull<VehicleViewportUserComponent>(user);
        if (state == null)
            return;

        var previousTarget = state.PreviousTarget is { } prev && !TerminatingOrDeleted(prev) ? prev : (EntityUid?) null;

        if (!TerminatingOrDeleted(user) && TryComp(user, out EyeComponent? eye))
            _eye.SetTarget(user, previousTarget, eye);

        if (!TerminatingOrDeleted(user) && state.Source != null)
            _viewToggle.DisableViewToggle(user, state.Source.Value);

        if (state.PeekTarget is { } peekTarget && Exists(peekTarget))
            QueueDel(peekTarget);

        state.PreviousTarget = null;
        state.Source = null;
        state.PeekTarget = null;

        if (removeComponents)
        {
            RemCompDeferred<VehicleViewportUserComponent>(user);
            RemCompDeferred<VehicleWatchingComponent>(user);
        }
    }
    // Stories-VehicleViewport-End
}
