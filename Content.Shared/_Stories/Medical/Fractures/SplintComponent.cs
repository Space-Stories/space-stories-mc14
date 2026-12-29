using Content.Shared.Stacks;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Stories.Medical.Fractures;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SplintComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Indestructible;

    [DataField, AutoNetworkedField]
    public TimeSpan ApplyDelay = TimeSpan.FromSeconds(4);

    [DataField]
    public ProtoId<StackPrototype>? StackType;
}
