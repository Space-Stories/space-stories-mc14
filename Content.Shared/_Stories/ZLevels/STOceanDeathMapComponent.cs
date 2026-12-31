using Robust.Shared.GameStates;

namespace Content.Shared._Stories.ZLevels;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class STOceanDeathMapComponent : Component
{
    [DataField, AutoNetworkedField]
    public string OceanTileId = "STFloorNavalisOcean";
}
