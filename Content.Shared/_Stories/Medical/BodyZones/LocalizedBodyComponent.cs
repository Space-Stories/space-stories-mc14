using Robust.Shared.GameStates;

namespace Content.Shared._Stories.Medical.BodyZones;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(LocalizedBodySystem))]
public sealed partial class LocalizedBodyComponent : Component
{
    [DataField, AutoNetworkedField]
    public BodyZone DefaultZone = BodyZone.Chest;

    [ViewVariables]
    public Dictionary<BodyZone, EntityUid> Limbs = new();
}
