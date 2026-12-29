using Content.Shared._Stories.Medical.BodyZones;
using Robust.Shared.GameStates;

namespace Content.Shared._Stories.Medical.Targeting;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class StoriesTargetingComponent : Component
{
    [DataField, AutoNetworkedField]
    public BodyZone SelectedZone = BodyZone.Chest;
}
