using System.Numerics;

namespace Content.Shared._Stories.Weather;

[RegisterComponent]
[Access(Other = AccessPermissions.Read)]
public sealed partial class WeatherSirenVisualsComponent : Component
{
    [DataField(required: true)]
    public Dictionary<Direction, Vector2> PixelOffsets = new();
}
