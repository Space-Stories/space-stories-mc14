using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._Stories.Medical.Surgery;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class AnestheticTankComponent : Component
{
    [DataField, AutoNetworkedField]
    public float Pressure = 1013f;

    [DataField, AutoNetworkedField]
    public float MaxPressure = 1013f;
}

[RegisterComponent, NetworkedComponent]
public sealed partial class OptableMaskComponent : Component;

[Serializable, NetSerializable]
public enum OperatingTableVisuals : byte
{
    State,
}

[Serializable, NetSerializable]
public enum OperatingTableState : byte
{
    Off,
    Idle,
    Active,
}
