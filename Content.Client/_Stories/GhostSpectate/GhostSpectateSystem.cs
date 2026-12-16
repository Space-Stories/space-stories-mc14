using Content.Client._RMC14.NightVision;
using Content.Client.Eye;
using Content.Client.UserInterface.Systems.Storage;
using Content.Shared._Stories.GhostSpectate;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Shared.Player;

namespace Content.Client._Stories.GhostSpectate;

public sealed class GhostSpectateSystem : SharedGhostSpectateSystem
{
    [Dependency] private readonly SharedEyeSystem _eye = default!;
    [Dependency] private readonly ILightManager _lightManager = default!;
    [Dependency] private readonly IOverlayManager _overlay = default!;
    [Dependency] private readonly IPlayerManager _player = default!;
    [Dependency] private readonly SharedPointLightSystem _pointLight = default!;
    [Dependency] private readonly SpriteSystem _sprite = default!;
    [Dependency] private readonly IUserInterfaceManager _uiManager = default!;

    private EntityUid? _currentViewed;
    private bool _savedPointLight;
    private bool _savedHalfBright;
    private bool _savedThreeQuartersBright;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GhostSpectateComponent, AfterAutoHandleStateEvent>(OnAfterHandleState);
        SubscribeLocalEvent<GhostSpectateComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<LocalPlayerAttachedEvent>(OnLocalPlayerAttached);
        SubscribeLocalEvent<LocalPlayerDetachedEvent>(OnLocalPlayerDetached);

        UpdatesAfter.Add(typeof(EyeLerpingSystem));
    }

    private void OnAfterHandleState(Entity<GhostSpectateComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (ent.Owner == _player.LocalEntity)
            RefreshViewedEntity(ent.Owner);
    }

    private void OnShutdown(Entity<GhostSpectateComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Owner == _player.LocalEntity)
            RefreshViewedEntity(_player.LocalEntity);
    }

    private void OnLocalPlayerAttached(LocalPlayerAttachedEvent args)
    {
        RefreshViewedEntity(args.Entity);
    }

    private void OnLocalPlayerDetached(LocalPlayerDetachedEvent args)
    {
        RefreshViewedEntity(null);
    }

    private void RefreshViewedEntity(EntityUid? localEntity)
    {
        var newViewed = GetViewedEntity(localEntity);
        if (newViewed == _currentViewed)
            return;

        var oldViewed = _currentViewed;
        var wasSpectating = oldViewed != null && oldViewed != localEntity;
        var isSpectating = newViewed != null && newViewed != localEntity;

        if (!wasSpectating && isSpectating && localEntity != null)
        {
            if (TryComp<PointLightComponent>(localEntity.Value, out var light))
            {
                _savedPointLight = light.Enabled;
                _pointLight.SetEnabled(localEntity.Value, false, light);
            }
            else
            {
                _savedPointLight = false;
            }

            _savedHalfBright = _overlay.HasOverlay<HalfNightVisionBrightnessOverlay>();
            if (_savedHalfBright)
                _overlay.RemoveOverlay<HalfNightVisionBrightnessOverlay>();

            _savedThreeQuartersBright = _overlay.HasOverlay<ThreeQuartersVisionBrightnessOverlay>();
            if (_savedThreeQuartersBright)
                _overlay.RemoveOverlay<ThreeQuartersVisionBrightnessOverlay>();

            if (TryComp<SpriteComponent>(localEntity.Value, out var sprite))
                _sprite.SetVisible((localEntity.Value, sprite), false);
        }

        _currentViewed = newViewed;
        _uiManager.GetUIController<StorageUIController>().CloseAllReadOnlyStorage();

        if (wasSpectating && !isSpectating)
        {
            _lightManager.Enabled = true;
            _lightManager.DrawLighting = true;

            if (localEntity != null && Exists(localEntity.Value))
            {
                if (_savedPointLight && TryComp<PointLightComponent>(localEntity.Value, out var light))
                    _pointLight.SetEnabled(localEntity.Value, true, light);

                if (_savedHalfBright && !_overlay.HasOverlay<HalfNightVisionBrightnessOverlay>())
                    _overlay.AddOverlay(new HalfNightVisionBrightnessOverlay());

                if (_savedThreeQuartersBright && !_overlay.HasOverlay<ThreeQuartersVisionBrightnessOverlay>())
                    _overlay.AddOverlay(new ThreeQuartersVisionBrightnessOverlay());

                if (TryComp<SpriteComponent>(localEntity.Value, out var sprite))
                    _sprite.SetVisible((localEntity.Value, sprite), true);
            }

            _savedPointLight = false;
            _savedHalfBright = false;
            _savedThreeQuartersBright = false;
        }

        var ev = new ViewedEntityChangedEvent(oldViewed, newViewed);
        RaiseLocalEvent(ref ev);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_player.LocalEntity is not { } local)
            return;

        if (!TryGetSpectatedTarget(local, out var target))
        {
            if (_currentViewed != null && _currentViewed != local)
                RefreshViewedEntity(local);
            return;
        }

        if (_currentViewed != target)
            RefreshViewedEntity(local);

        if (TryComp<EyeComponent>(local, out var localEye) &&
            TryComp<EyeComponent>(target, out var targetEye))
        {
            _eye.SetOffset(local, targetEye.Offset, localEye);
            _eye.SetRotation(local, targetEye.Rotation, localEye);
        }
    }
}
