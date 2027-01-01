using Robust.Shared.GameStates;

namespace Content.Shared._RMC14.Xenonids.Gorilla;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class XenoGorillaWeightComponent : Component
{
    [DataField, AutoNetworkedField]
    public float Weight = 100f;
}
