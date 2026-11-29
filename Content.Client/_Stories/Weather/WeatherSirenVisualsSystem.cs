using Content.Shared._Stories.Weather;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Placement;

namespace Content.Client._Stories.Weather;

public sealed class WeatherSirenVisualsSystem : EntitySystem
{
    [Dependency] private readonly IPlacementManager _placement = default!;
    [Dependency] private readonly SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<WeatherSirenVisualsComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<WeatherSirenVisualsComponent, MoveEvent>(OnMove);
        _placement.DirectionChanged += OnPlacementDirectionChanged;
    }

    public override void Shutdown()
    {
        _placement.DirectionChanged -= OnPlacementDirectionChanged;
        base.Shutdown();
    }

    private void OnStartup(Entity<WeatherSirenVisualsComponent> ent, ref ComponentStartup args)
    {
        var transform = Transform(ent);
        var rotation = transform.LocalRotation;
        if (transform.ParentUid == EntityUid.Invalid &&
            _placement is PlacementManager { IsActive: true, CurrentPlacementOverlayEntity: null } placement &&
            MetaData(ent).EntityPrototype == placement.CurrentPrototype)
        {
            rotation = placement.Direction.ToAngle();
        }

        SetOffset(ent, rotation);
    }

    private void OnMove(Entity<WeatherSirenVisualsComponent> ent, ref MoveEvent args)
    {
        if (args.NewRotation != args.OldRotation)
            SetOffset(ent, args.NewRotation);
    }

    private void OnPlacementDirectionChanged(object? sender, EventArgs args)
    {
        if (_placement is PlacementManager { CurrentPlacementOverlayEntity: { } uid } placement &&
            TryComp<WeatherSirenVisualsComponent>(uid, out var visuals))
        {
            SetOffset((uid, visuals), placement.Direction.ToAngle());
        }
    }

    private void SetOffset(Entity<WeatherSirenVisualsComponent> ent, Angle rotation)
    {
        if (!TryComp<SpriteComponent>(ent.Owner, out var sprite))
            return;

        var offset = ent.Comp.PixelOffsets.GetValueOrDefault(rotation.GetCardinalDir()) / EyeManager.PixelsPerMeter;
        _sprite.SetOffset((ent.Owner, sprite), (-rotation).RotateVec(offset));
    }
}
