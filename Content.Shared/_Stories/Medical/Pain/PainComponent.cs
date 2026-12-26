using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._Stories.Medical.Pain;

[Serializable, NetSerializable]
public enum PainLevel : byte
{
    None = 0,
    Low = 1,
    Moderate = 2,
    High = 3,
    Severe = 4,
    Horrible = 5,
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class PainComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool FeelsPain = true;

    [DataField, AutoNetworkedField]
    public float Pain;

    [DataField, AutoNetworkedField]
    public float PainReduction;

    [DataField, AutoNetworkedField]
    public PainLevel Level = PainLevel.None;

    [DataField, AutoNetworkedField]
    public bool InPainCrit;

    [DataField]
    public float PainCritThreshold = 140f;
}
