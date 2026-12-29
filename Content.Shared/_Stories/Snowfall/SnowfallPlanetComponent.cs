using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Stories.Snowfall;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SnowfallPlanetComponent : Component
{
    [DataField, AutoNetworkedField]
    public float Chance = 1f;

    [DataField, AutoNetworkedField]
    public EntProtoId SnowPrototype = "STSnowDrift";

    [DataField, AutoNetworkedField]
    public float Coverage = 1f;

    [DataField, AutoNetworkedField]
    public float NoiseScale = 0.11f;

    [DataField, AutoNetworkedField]
    public List<string> IgnoredTileSubstrings = new();

    [DataField, AutoNetworkedField]
    public HashSet<string> IgnoredTileIds = new();

    [DataField, AutoNetworkedField]
    public bool IgnoreLandingZone;
}
