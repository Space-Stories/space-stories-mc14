using System.Numerics;
using Content.Shared._RMC14.Stun;
using Content.Shared._Stories.GhostSpectate;
using Content.Shared.StatusEffectNew;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;

namespace Content.Client._RMC14.Stun;

public sealed class DazedOverlay : Overlay
{
    private static readonly ProtoId<ShaderPrototype> CircleMaskShader = "GradientCircleMask";

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    private readonly IEntityManager _entManager;
    private readonly IPlayerManager _playerManager;
    private readonly SharedGhostSpectateSystem _ghostSpectate; // Stories-GhostSpectate
    private readonly SharedStatusEffectsSystem _statusEffect;

    private readonly ShaderInstance _vignetteShader;

    private const float MinVisionScale = 0.1f;
    private const float MaxVisionScale = 1f;

    public DazedOverlay(IEntityManager entManager, IPlayerManager playerManager, IPrototypeManager prototypeManager)
    {
        _entManager = entManager;
        _playerManager = playerManager;
        _ghostSpectate = entManager.System<SharedGhostSpectateSystem>(); // Stories-GhostSpectate
        _statusEffect = entManager.System<SharedStatusEffectsSystem>();

        _vignetteShader = prototypeManager.Index(CircleMaskShader).InstanceUnique();
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        // Stories-GhostSpectate-Start
        var localEntity = _ghostSpectate.GetViewedEntity(_playerManager.LocalEntity);
        // Stories-GhostSpectate-End

        if (localEntity == null)
            return;

        // Stories-NewMed-Start
        if (!_entManager.TryGetComponent(_playerManager.LocalEntity, out EyeComponent? eyeComp))
            return;
        if (args.Viewport.Eye != eyeComp.Eye &&
            (args.Viewport.Eye is not Content.Client.Viewport.ScalingViewport.ZEye zEye || zEye.Depth != zEye.HighestDepth))
            return;
        // Stories-NewMed-End

        if (!_statusEffect.TryGetStatusEffect(localEntity.Value, RMCDazedSystem.StatusEffectDazed, out var statusEffect))
            return;

        if (!_entManager.TryGetComponent(statusEffect, out RMCDazedComponent? dazed))
            return;

        var handle = args.WorldHandle;
        var viewport = args.WorldAABB;
        var visionRadius = args.ViewportBounds.Width * Math.Clamp(1f - dazed.VisionReduction, MinVisionScale, MaxVisionScale);

        _vignetteShader.SetParameter("color", new Vector3(dazed.Color.R, dazed.Color.G, dazed.Color.B));
        _vignetteShader.SetParameter("darknessAlphaOuter", dazed.Alpha);
        _vignetteShader.SetParameter("darknessAlphaInner", dazed.InnerAlpha);

        _vignetteShader.SetParameter("innerCircleRadius", dazed.OuterFadeStart * visionRadius);
        _vignetteShader.SetParameter("innerCircleMaxRadius", dazed.OuterFadeStart * visionRadius);

        _vignetteShader.SetParameter("outerCircleRadius", dazed.OuterFadeEnd * visionRadius);
        _vignetteShader.SetParameter("outerCircleMaxRadius", dazed.OuterFadeEnd * visionRadius);

        handle.UseShader(_vignetteShader);
        handle.DrawRect(viewport, Color.White);
        handle.UseShader(null);
    }
}
