using Content.Shared._Stories.GhostSpectate;
using Content.Shared.Eye.Blinding.Components;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Player;

namespace Content.Client.Eye.Blinding;

public sealed partial class BlurryVisionSystem : EntitySystem
{
    [Dependency] private SharedGhostSpectateSystem _ghostSpectate = default!; // Stories-GhostSpectate
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IOverlayManager _overlayMan = default!;
    private BlurryVisionOverlay _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BlurryVisionComponent, ComponentInit>(OnBlurryInit);
        SubscribeLocalEvent<BlurryVisionComponent, ComponentShutdown>(OnBlurryShutdown);

        SubscribeLocalEvent<BlurryVisionComponent, LocalPlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<BlurryVisionComponent, LocalPlayerDetachedEvent>(OnPlayerDetached);
        // Stories-GhostSpectate-Start
        SubscribeLocalEvent<ViewedEntityChangedEvent>(OnViewedEntityChanged);
        // Stories-GhostSpectate-End

        _overlay = new();
    }

    // Stories-GhostSpectate-Start
    private void OnViewedEntityChanged(ref ViewedEntityChangedEvent args)
    {
        if (args.NewEntity is { } newEnt && HasComp<BlurryVisionComponent>(newEnt))
            _overlayMan.AddOverlay(_overlay);
        else
            _overlayMan.RemoveOverlay(_overlay);
    }
    // Stories-GhostSpectate-End

    private void OnPlayerAttached(EntityUid uid, BlurryVisionComponent component, LocalPlayerAttachedEvent args)
    {
        _overlayMan.AddOverlay(_overlay);
    }

    private void OnPlayerDetached(EntityUid uid, BlurryVisionComponent component, LocalPlayerDetachedEvent args)
    {
        _overlayMan.RemoveOverlay(_overlay);
    }

    private void OnBlurryInit(EntityUid uid, BlurryVisionComponent component, ComponentInit args)
    {
        // Stories-GhostSpectate-Start
        if (_ghostSpectate.GetViewedEntity(_player.LocalEntity) == uid)
        // Stories-GhostSpectate-End
            _overlayMan.AddOverlay(_overlay);
    }

    private void OnBlurryShutdown(EntityUid uid, BlurryVisionComponent component, ref ComponentShutdown args)
    {
        // Stories-GhostSpectate-Start
        if (_ghostSpectate.GetViewedEntity(_player.LocalEntity) == uid)
        // Stories-GhostSpectate-End
        {
            _overlayMan.RemoveOverlay(_overlay);
        }
    }
}
