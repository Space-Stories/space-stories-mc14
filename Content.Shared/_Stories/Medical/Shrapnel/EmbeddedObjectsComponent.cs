using Robust.Shared.GameStates;

namespace Content.Shared._Stories.Medical.Shrapnel;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class EmbeddedObjectsComponent : Component
{
    [DataField, AutoNetworkedField]
    public List<EntityUid> Items = new();
}
