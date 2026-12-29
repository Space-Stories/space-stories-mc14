using Content.Client._Stories.NightVision;
using Content.Shared._RMC14.NightVision;
using Content.Shared._Stories.GhostSpectate;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Player;

namespace Content.Client._RMC14.NightVision;

public sealed partial class NightVisionSystem : SharedNightVisionSystem
{
    [Dependency] private readonly SharedGhostSpectateSystem _ghostSpectate = default!; // Stories-GhostSpectate
    [Dependency] private readonly ILightManager _light = default!;
    [Dependency] private readonly IOverlayManager _overlay = default!;
    [Dependency] private readonly IPlayerManager _player = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<NightVisionComponent, LocalPlayerAttachedEvent>(OnNightVisionAttached);
        SubscribeLocalEvent<NightVisionComponent, LocalPlayerDetachedEvent>(OnNightVisionDetached);
        // Stories-GhostSpectate-Start
        SubscribeLocalEvent<ViewedEntityChangedEvent>(OnViewedEntityChanged);
        // Stories-GhostSpectate-End
    }

    // Stories-GhostSpectate-Start
    private void OnViewedEntityChanged(ref ViewedEntityChangedEvent args)
    {
        if (args.NewEntity is { } newEnt && TryComp<NightVisionComponent>(newEnt, out var nv))
            NightVisionChanged((newEnt, nv));
        else
            Off();
    }
    // Stories-GhostSpectate-End

    private void OnNightVisionAttached(Entity<NightVisionComponent> ent, ref LocalPlayerAttachedEvent args)
    {
        NightVisionChanged(ent);
    }

    private void OnNightVisionDetached(Entity<NightVisionComponent> ent, ref LocalPlayerDetachedEvent args)
    {
        Off();
    }

    protected override void NightVisionChanged(Entity<NightVisionComponent> ent)
    {
        // Stories-GhostSpectate-Start
        if (ent != _ghostSpectate.GetViewedEntity(_player.LocalEntity))
        // Stories-GhostSpectate-End
            return;

        switch (ent.Comp.State)
        {
            case NightVisionState.Off:
                Off();
                break;
            case NightVisionState.Half:
                Half(ent);
                break;
            case NightVisionState.ThreeQuarters:
                ThreeQuarters(ent);
                break;
            case NightVisionState.Full:
                Full(ent);
                break;
            default:
                throw new ArgumentOutOfRangeException();
        }
    }

    protected override void NightVisionRemoved(Entity<NightVisionComponent> ent)
    {
        // Stories-GhostSpectate-Start
        if (ent != _ghostSpectate.GetViewedEntity(_player.LocalEntity))
        // Stories-GhostSpectate-End
            return;

        Off();
    }

    // Stories-MesonFix-Start
    private void SetMesons(bool on)
    {
        if (on)
        {
            if (!_overlay.HasOverlay<STMesonOverlay>())
                _overlay.AddOverlay(new STMesonOverlay());
        }
        else
        {
            _overlay.RemoveOverlay<STMesonOverlay>();
        }
    }

    private void RemoveOverlays()
    {
        _overlay.RemoveOverlay<NightVisionOverlay>();
        _overlay.RemoveOverlay<NightVisionFilterOverlay>();
        _overlay.RemoveOverlay<HalfNightVisionBrightnessOverlay>();
        _overlay.RemoveOverlay<ThreeQuartersVisionBrightnessOverlay>();
    }
    // Stories-MesonFix-End

    private void Off()
    {
        RemoveOverlays(); // Stories-MesonFix
        _light.DrawLighting = true;
        SetMesons(false);
    }

    private void Half(Entity<NightVisionComponent> ent)
    {
        RemoveOverlays(); // Stories-MesonFix

        if (ent.Comp.Overlay)
            _overlay.AddOverlay(new NightVisionOverlay());

        if (ent.Comp.Green)
            _overlay.AddOverlay(new NightVisionFilterOverlay());

        _overlay.AddOverlay(new HalfNightVisionBrightnessOverlay());

        _light.DrawLighting = true;
        SetMesons(ent.Comp.Mesons);
    }

    private void ThreeQuarters(Entity<NightVisionComponent> ent)
    {
        if (ent.Comp.Overlay)
            _overlay.AddOverlay(new NightVisionOverlay());

        if (ent.Comp.Green)
            _overlay.AddOverlay(new NightVisionFilterOverlay());

        _overlay.RemoveOverlay<HalfNightVisionBrightnessOverlay>();
        _overlay.AddOverlay(new ThreeQuartersVisionBrightnessOverlay());

        _light.DrawLighting = true;
        SetMesons(ent.Comp.Mesons);
    }

    private void Full(Entity<NightVisionComponent> ent)
    {
        RemoveOverlays(); // Stories-MesonFix

        if (ent.Comp.Overlay)
            _overlay.AddOverlay(new NightVisionOverlay());

        if (ent.Comp.Green)
            _overlay.AddOverlay(new NightVisionFilterOverlay());

        _light.DrawLighting = false;
        SetMesons(ent.Comp.Mesons);
    }
}
