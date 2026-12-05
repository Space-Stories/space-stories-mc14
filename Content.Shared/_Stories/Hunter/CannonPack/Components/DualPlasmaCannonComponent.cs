using Robust.Shared.GameStates;

namespace Content.Shared._Stories.Hunter.CannonPack.Components;

[RegisterComponent] [NetworkedComponent] [AutoGenerateComponentState]
public sealed partial class DualPlasmaCannonComponent : Component
{
    [DataField] [AutoNetworkedField]
    public NetEntity? Pack;

    [DataField] [AutoNetworkedField]
    public bool IsLeft;
}
