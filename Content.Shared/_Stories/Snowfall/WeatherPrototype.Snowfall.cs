using System.Numerics;
using Robust.Shared.Utility;

// ReSharper disable CheckNamespace
namespace Content.Shared.Weather;

public sealed partial class WeatherPrototype
{
    [DataField]
    public List<WeatherParallaxLayer>? ParallaxLayers;
}

[DataDefinition]
public sealed partial class WeatherParallaxLayer
{
    [DataField(required: true)]
    public SpriteSpecifier Sprite = default!;

    [DataField]
    public Vector2 Scrolling;

    [DataField]
    public float Scale = 1f;

    [DataField]
    public float Slowness;

    [DataField]
    public Color Color = Color.White;

    [DataField]
    public float IndoorAlphaMultiplier = 1f;
}
