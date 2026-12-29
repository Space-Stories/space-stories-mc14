using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._Stories.Medical.Blood;

[Serializable, NetSerializable]
public enum BloodTypeKind : byte
{
    OMinus,
    OPlus,
    AMinus,
    APlus,
    BMinus,
    BPlus,
    ABMinus,
    ABPlus,
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class BloodTypeComponent : Component
{
    [DataField, AutoNetworkedField]
    public BloodTypeKind BloodType = BloodTypeKind.OPlus;

    [DataField, AutoNetworkedField]
    public bool RandomizeOnInit = true;
}
