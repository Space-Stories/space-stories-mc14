using Content.Shared._RMC14.Stun;
using Content.Shared._Stories.GhostSpectate;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Client._RMC14.Stun;

public sealed partial class DazedUiController : EntitySystem
{
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private SharedGhostSpectateSystem _ghostSpectate = default!; // Stories-GhostSpectate
    [Dependency] private IOverlayManager _overlayManager = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;

    private DazedOverlay _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();

        _overlay = new DazedOverlay(_entityManager, _playerManager, _prototypeManager);

        SubscribeLocalEvent<LocalPlayerAttachedEvent>(OnPlayerAttach);
        SubscribeLocalEvent<LocalPlayerDetachedEvent>(OnPlayerDetached);

        SubscribeLocalEvent<RMCDazedComponent, ComponentStartup>(OnStartup);
        // Stories-GhostSpectate-Start
        SubscribeLocalEvent<ViewedEntityChangedEvent>(OnViewedEntityChanged);
        // Stories-GhostSpectate-End
    }

    // Stories-GhostSpectate-Start
    private void OnViewedEntityChanged(ref ViewedEntityChangedEvent args)
    {
        if (args.NewEntity != null)
        {
            if (!_overlayManager.HasOverlay<DazedOverlay>())
                _overlayManager.AddOverlay(_overlay);
        }
        else if (_overlayManager.HasOverlay<DazedOverlay>())
        {
            _overlayManager.RemoveOverlay(_overlay);
        }
    }
    // Stories-GhostSpectate-End

    private void OnPlayerAttach(LocalPlayerAttachedEvent args)
    {
        if (!_overlayManager.HasOverlay<DazedOverlay>())
            _overlayManager.AddOverlay(_overlay);
    }

    private void OnPlayerDetached(LocalPlayerDetachedEvent args)
    {
        if (_overlayManager.HasOverlay<DazedOverlay>())
             _overlayManager.RemoveOverlay(_overlay);
    }

    private void OnStartup(Entity<RMCDazedComponent> ent, ref ComponentStartup args)
    {
        // Stories-GhostSpectate-Start
        if (ent == _ghostSpectate.GetViewedEntity(_playerManager.LocalEntity))
        // Stories-GhostSpectate-End
        {
            if (!_overlayManager.HasOverlay<DazedOverlay>())
                _overlayManager.AddOverlay(_overlay);
        }
    }
}
