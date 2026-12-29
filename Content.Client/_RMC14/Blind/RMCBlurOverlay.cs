using Content.Shared._RMC14.BlurredVision;
using Content.Shared._Stories.GhostSpectate;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;

namespace Content.Client._RMC14.Blind;

public sealed partial class RMCBlurOverlay : Overlay
{
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private IEntityManager _entityManager = default!;
    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public override bool RequestScreenTexture => true;
    private readonly ShaderInstance _blurShader;

    private const float BlurAmount = 0.01f;

    public RMCBlurOverlay(IEntityManager entManager)
    {
        IoCManager.InjectDependencies(this);
        _blurShader = _prototypeManager.Index<ShaderPrototype>("RMCBlurryVisionX").InstanceUnique();
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        if (!_entityManager.TryGetComponent(_playerManager.LocalEntity, out EyeComponent? eyeComp))
            return false;

        // Stories-GhostSpectate-Start
        var viewed = _entityManager.System<SharedGhostSpectateSystem>().GetViewedEntity(_playerManager.LocalEntity);
        if (!_entityManager.HasComponent<RMCBlindedComponent>(viewed))
        // Stories-GhostSpectate-End
            return false;

        // Stories-ZLevels-Start
        return args.Viewport.Eye == eyeComp.Eye ||
               (args.Viewport.Eye is Content.Client.Viewport.ScalingViewport.ZEye zEye && zEye.Depth == zEye.HighestDepth);
        // Stories-ZLevels-End
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (ScreenTexture == null)
            return;

        // Stories-GhostSpectate-Start
        var playerEntity = _entityManager.System<SharedGhostSpectateSystem>().GetViewedEntity(_playerManager.LocalEntity);
        // Stories-GhostSpectate-End

        if (playerEntity == null)
            return;

        var handle = args.WorldHandle;
        _blurShader.SetParameter("SCREEN_TEXTURE", ScreenTexture);
        _blurShader.SetParameter("BLUR_AMOUNT", BlurAmount);
        handle.UseShader(_blurShader);
        handle.DrawRect(args.WorldBounds, Color.White);
        handle.UseShader(null);
    }
}
