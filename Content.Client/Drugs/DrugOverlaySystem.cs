using Content.Shared._Stories.GhostSpectate;
using Content.Shared.Drugs;
using Content.Shared.StatusEffectNew;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Player;
using Robust.Shared.Random;

namespace Content.Client.Drugs;

/// <summary>
///     System to handle drug related overlays.
/// </summary>
public sealed partial class DrugOverlaySystem : EntitySystem
{
    [Dependency] private SharedGhostSpectateSystem _ghostSpectate = default!; // Stories-GhostSpectate
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IOverlayManager _overlayMan = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedStatusEffectsSystem _statusEffects = default!; // Stories-GhostSpectate

    private RainbowOverlay _overlay = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SeeingRainbowsStatusEffectComponent, StatusEffectAppliedEvent>(OnApplied);
        SubscribeLocalEvent<SeeingRainbowsStatusEffectComponent, StatusEffectRemovedEvent>(OnRemoved);

        SubscribeLocalEvent<SeeingRainbowsStatusEffectComponent, StatusEffectRelayedEvent<LocalPlayerAttachedEvent>>(OnPlayerAttached);
        SubscribeLocalEvent<SeeingRainbowsStatusEffectComponent, StatusEffectRelayedEvent<LocalPlayerDetachedEvent>>(OnPlayerDetached);
        // Stories-GhostSpectate-Start
        SubscribeLocalEvent<ViewedEntityChangedEvent>(OnViewedEntityChanged);
        // Stories-GhostSpectate-End

        _overlay = new();
    }

    // Stories-GhostSpectate-Start
    private void OnViewedEntityChanged(ref ViewedEntityChangedEvent args)
    {
        if (args.NewEntity is { } newEnt && _statusEffects.HasEffectComp<SeeingRainbowsStatusEffectComponent>(newEnt))
        {
            _overlay.Phase = _random.NextFloat(MathF.Tau);
            _overlayMan.AddOverlay(_overlay);
        }
        else
        {
            _overlay.Intoxication = 0;
            _overlay.TimeTicker = 0;
            _overlayMan.RemoveOverlay(_overlay);
        }
    }
    // Stories-GhostSpectate-End

    private void OnRemoved(Entity<SeeingRainbowsStatusEffectComponent> ent, ref StatusEffectRemovedEvent args)
    {
        // Stories-GhostSpectate-Start
        if (_ghostSpectate.GetViewedEntity(_player.LocalEntity) != args.Target)
        // Stories-GhostSpectate-End
            return;

        _overlay.Intoxication = 0;
        _overlay.TimeTicker = 0;
        _overlayMan.RemoveOverlay(_overlay);
    }

    private void OnApplied(Entity<SeeingRainbowsStatusEffectComponent> ent, ref StatusEffectAppliedEvent args)
    {
        // Stories-GhostSpectate-Start
        if (_ghostSpectate.GetViewedEntity(_player.LocalEntity) != args.Target)
        // Stories-GhostSpectate-End
            return;

        _overlay.Phase = _random.NextFloat(MathF.Tau); // random starting phase for movement effect
        _overlayMan.AddOverlay(_overlay);
    }

    private void OnPlayerAttached(Entity<SeeingRainbowsStatusEffectComponent> ent, ref StatusEffectRelayedEvent<LocalPlayerAttachedEvent> args)
    {
        _overlayMan.AddOverlay(_overlay);
    }

    private void OnPlayerDetached(Entity<SeeingRainbowsStatusEffectComponent> ent, ref StatusEffectRelayedEvent<LocalPlayerDetachedEvent> args)
    {
        _overlay.Intoxication = 0;
        _overlay.TimeTicker = 0;
        _overlayMan.RemoveOverlay(_overlay);
    }
}
