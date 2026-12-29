using Robust.Shared.GameStates;

namespace Content.Shared._Stories.Snowfall;

[RegisterComponent, NetworkedComponent]
[Access(typeof(SnowDriftSystem))]
public sealed partial class AffectedBySnowComponent : Component;
