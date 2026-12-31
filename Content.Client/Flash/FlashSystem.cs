using Content.Shared._Stories.GhostSpectate;
using Content.Shared.Flash;
using Content.Shared.Flash.Components;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Player;

namespace Content.Client.Flash;

public sealed partial class FlashSystem : SharedFlashSystem
{
    [Dependency] private SharedGhostSpectateSystem _ghostSpectate = default!; // Stories-GhostSpectate
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IOverlayManager _overlayMan = default!;

    private FlashOverlay _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<FlashedComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<FlashedComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<FlashedComponent, LocalPlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<FlashedComponent, LocalPlayerDetachedEvent>(OnPlayerDetached);
        // Stories-GhostSpectate-Start
        SubscribeLocalEvent<ViewedEntityChangedEvent>(OnViewedEntityChanged);
        // Stories-GhostSpectate-End

        _overlay = new();
    }

    // Stories-GhostSpectate-Start
    private void OnViewedEntityChanged(ref ViewedEntityChangedEvent args)
    {
        if (args.NewEntity is { } newEnt && HasComp<FlashedComponent>(newEnt))
        {
            _overlay.RequestScreenTexture = true;
            _overlayMan.AddOverlay(_overlay);
        }
        else
        {
            _overlay.ScreenshotTexture = null;
            _overlay.RequestScreenTexture = false;
            _overlayMan.RemoveOverlay(_overlay);
        }
    }
    // Stories-GhostSpectate-End

    private void OnPlayerAttached(EntityUid uid, FlashedComponent component, LocalPlayerAttachedEvent args)
    {
        _overlayMan.AddOverlay(_overlay);
    }

    private void OnPlayerDetached(EntityUid uid, FlashedComponent component, LocalPlayerDetachedEvent args)
    {
        _overlay.ScreenshotTexture = null;
        _overlay.RequestScreenTexture = false;
        _overlayMan.RemoveOverlay(_overlay);
    }

    private void OnInit(EntityUid uid, FlashedComponent component, ComponentInit args)
    {
        // Stories-GhostSpectate-Start
        if (_ghostSpectate.GetViewedEntity(_player.LocalEntity) == uid)
        // Stories-GhostSpectate-End
        {
            _overlay.RequestScreenTexture = true;
            _overlayMan.AddOverlay(_overlay);
        }
    }

    private void OnShutdown(EntityUid uid, FlashedComponent component, ref ComponentShutdown args)
    {
        // Stories-GhostSpectate-Start
        if (_ghostSpectate.GetViewedEntity(_player.LocalEntity) == uid)
        // Stories-GhostSpectate-End
        {
            _overlay.ScreenshotTexture = null;
            _overlay.RequestScreenTexture = false;
            _overlayMan.RemoveOverlay(_overlay);
        }
    }
}
