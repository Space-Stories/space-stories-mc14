using Content.Client.UserInterface.Systems.Actions;
using Content.Shared._RMC14.Xenonids.Despoiler.Barrage;
using Content.Shared.ActionBlocker;
using Content.Shared.GameTicking;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Shared.Input;
using Robust.Shared.Input.Binding;
using Robust.Shared.Map;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Client._RMC14.Xenonids.Despoiler;

public sealed partial class XenoDespoilerBarrageInputSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private IInputManager _input = default!;
    [Dependency] private MapSystem _map = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private IUserInterfaceManager _uiManager = default!; // Stories-DespoilerCancel

    private EntityQuery<XenoDespoilerArmedBarrageComponent> _armedQuery;
    private EntityQuery<XenoDespoilerChargingBarrageComponent> _chargingQuery;

    // Stories-DespoilerCancel-Start
    private Queue<(XenoDespoilerBarrageStartChargeRequest? ChargeRequest, XenoDespoilerBarrageFireRequest? FireRequest, XenoDespoilerBarrageCancelRequest? CancelRequest)> _queuedRequests = [];
    // Stories-DespoilerCancel-End

    public override void Initialize()
    {
        _armedQuery = GetEntityQuery<XenoDespoilerArmedBarrageComponent>();
        _chargingQuery = GetEntityQuery<XenoDespoilerChargingBarrageComponent>();

        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnCleanup);
        SubscribeLocalEvent<XenoDespoilerArmedBarrageComponent, LocalPlayerAttachedEvent>(OnArmedAttached); // Stories-DespoilerCancel
        SubscribeLocalEvent<XenoDespoilerArmedBarrageComponent, ComponentStartup>(OnArmedStartup); // Stories-DespoilerCancel

        // Stories-DespoilerCancel-Start
        CommandBinds.Builder
            .Bind(EngineKeyFunctions.Use, new PointerInputCmdHandler(OnUse, ignoreUp: false, outsidePrediction: true))
            .Bind(EngineKeyFunctions.UIRightClick, new PointerInputCmdHandler(OnCancel, ignoreUp: true, outsidePrediction: true))
            .Register<XenoDespoilerBarrageInputSystem>();
        // Stories-DespoilerCancel-End

        UpdatesOutsidePrediction = true;
        UpdatesBefore.Add(typeof(SharedPhysicsSystem));
    }

    private void OnCleanup(RoundRestartCleanupEvent ev)
    {
        _queuedRequests.Clear();
    }

    // Stories-DespoilerCancel-Start
    private void OnArmedAttached(Entity<XenoDespoilerArmedBarrageComponent> ent, ref LocalPlayerAttachedEvent args)
    {
        _uiManager.GetUIController<ActionUIController>().StopTargeting();
    }

    private void OnArmedStartup(Entity<XenoDespoilerArmedBarrageComponent> ent, ref ComponentStartup args)
    {
        if (_player.LocalEntity == ent.Owner)
            _uiManager.GetUIController<ActionUIController>().StopTargeting();
    }

    public void CancelBarrage()
    {
        if (_player.LocalEntity is not { } ent || !_armedQuery.HasComp(ent))
            return;

        _queuedRequests.Enqueue((null, null, new XenoDespoilerBarrageCancelRequest()));
    }
    // Stories-DespoilerCancel-End

    public override void Shutdown()
    {
        CommandBinds.Unregister<XenoDespoilerBarrageInputSystem>();
    }

    private bool OnUse(in PointerInputCmdHandler.PointerInputCmdArgs args)
    {
        if (_player.LocalEntity is not { } ent)
            return false;

        if (args.State == BoundKeyState.Down)
        {
            if (!_armedQuery.HasComp(ent) || _chargingQuery.HasComp(ent))
                return false;

            if (!_actionBlocker.CanConsciouslyPerformAction(ent))
                return false;

            if (!TryGetCursorCoords(out var coords))
                return false;

            _queuedRequests.Enqueue((new XenoDespoilerBarrageStartChargeRequest(GetNetCoordinates(coords)), null, null));
            return true;
        }

        if (args.State == BoundKeyState.Up)
        {
            if (!_chargingQuery.HasComp(ent))
                return false;

            if (!TryGetCursorCoords(out var coords))
                return false;

            _queuedRequests.Enqueue((null, new XenoDespoilerBarrageFireRequest(GetNetCoordinates(coords)), null));
            return true;
        }

        return false;
    }

    // Stories-DespoilerCancel-Start
    private bool OnCancel(in PointerInputCmdHandler.PointerInputCmdArgs args)
    {
        if (args.State != BoundKeyState.Down || _player.LocalEntity is not { } ent)
            return false;

        if (!_armedQuery.HasComp(ent) && !_chargingQuery.HasComp(ent))
            return false;

        _queuedRequests.Enqueue((null, null, new XenoDespoilerBarrageCancelRequest()));
        return true;
    }
    // Stories-DespoilerCancel-End

    private bool TryGetCursorCoords(out EntityCoordinates coords)
    {
        coords = default;
        var mousePos = _eye.PixelToMap(_input.MouseScreenPosition);

        EntityUid grid;
        if (_map.TryFindGridAt(mousePos, out var gridUid, out _))
            grid = gridUid;
        else if (_map.TryGetMap(mousePos.MapId, out var map))
            grid = map.Value;
        else
            return false;

        coords = _transform.ToCoordinates(grid, mousePos);
        return true;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!_timing.IsFirstTimePredicted)
            return;

        // Try to process input events in the same order they were given
        while (_queuedRequests.TryDequeue(out var request))
        {
            if (request.ChargeRequest is { } chargeRequest)
                RaisePredictiveEvent(chargeRequest);
            if (request.FireRequest is { } fireRequest)
                RaisePredictiveEvent(fireRequest);
            // Stories-DespoilerCancel-Start
            if (request.CancelRequest is { } cancelRequest)
                RaisePredictiveEvent(cancelRequest);
            // Stories-DespoilerCancel-End
        }
    }
}
