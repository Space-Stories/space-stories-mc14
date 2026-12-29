using Robust.Shared.GameStates;

namespace Content.Shared._Stories.Medical.Bleeding;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(BleedingSystem))]
public sealed partial class LimbBleedingComponent : Component
{
    [DataField, AutoNetworkedField]
    public float ExternalLoss;

    [DataField, AutoNetworkedField]
    public float ExternalDuration;

    [DataField, AutoNetworkedField]
    public float ExternalBuffer;

    [DataField, AutoNetworkedField]
    public int TickCounter;

    [DataField, AutoNetworkedField]
    public float InternalLoss;
}
