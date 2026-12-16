using Content.Shared._Stories.GhostSpectate;
using Content.Shared.Drunk;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Player;

namespace Content.Client.Drunk;

public sealed partial class DrunkSystem : SharedDrunkSystem
{
    [Dependency] private SharedGhostSpectateSystem _ghostSpectate = default!; // Stories-GhostSpectate
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IOverlayManager _overlayMan = default!;

    private DrunkOverlay _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DrunkComponent, ComponentInit>(OnDrunkInit);
        SubscribeLocalEvent<DrunkComponent, ComponentShutdown>(OnDrunkShutdown);

        SubscribeLocalEvent<DrunkComponent, LocalPlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<DrunkComponent, LocalPlayerDetachedEvent>(OnPlayerDetached);
        // Stories-GhostSpectate-Start
        SubscribeLocalEvent<ViewedEntityChangedEvent>(OnViewedEntityChanged);
        // Stories-GhostSpectate-End

        _overlay = new();
    }

    // Stories-GhostSpectate-Start
    private void OnViewedEntityChanged(ref ViewedEntityChangedEvent args)
    {
        if (args.NewEntity is { } newEnt && HasComp<DrunkComponent>(newEnt))
        {
            _overlayMan.AddOverlay(_overlay);
        }
        else
        {
            _overlay.CurrentBoozePower = 0;
            _overlayMan.RemoveOverlay(_overlay);
        }
    }
    // Stories-GhostSpectate-End

    private void OnPlayerAttached(EntityUid uid, DrunkComponent component, LocalPlayerAttachedEvent args)
    {
        _overlayMan.AddOverlay(_overlay);
    }

    private void OnPlayerDetached(EntityUid uid, DrunkComponent component, LocalPlayerDetachedEvent args)
    {
        _overlay.CurrentBoozePower = 0;
        _overlayMan.RemoveOverlay(_overlay);
    }

    private void OnDrunkInit(EntityUid uid, DrunkComponent component, ComponentInit args)
    {
        // Stories-GhostSpectate-Start
        if (_ghostSpectate.GetViewedEntity(_player.LocalEntity) == uid)
        // Stories-GhostSpectate-End
            _overlayMan.AddOverlay(_overlay);
    }

    private void OnDrunkShutdown(EntityUid uid, DrunkComponent component, ref ComponentShutdown args)
    {
        // Stories-GhostSpectate-Start
        if (_ghostSpectate.GetViewedEntity(_player.LocalEntity) == uid)
        // Stories-GhostSpectate-End
        {
            _overlay.CurrentBoozePower = 0;
            _overlayMan.RemoveOverlay(_overlay);
        }
    }
}
