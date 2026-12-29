using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Stories.Medical.Bioprinter;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class BioprinterComponent : Component
{
    [DataField, AutoNetworkedField]
    public int StoredMetal = 200;

    [DataField, AutoNetworkedField]
    public int MaxMetal = 500;

    [DataField, AutoNetworkedField]
    public bool Working;

    [DataField, AutoNetworkedField]
    public TimeSpan PrintEndTime;

    [DataField, AutoNetworkedField]
    public EntProtoId? PrintingProto;

    [DataField]
    public int MetalCost = 100;

    [DataField]
    public TimeSpan PrintDuration = TimeSpan.FromSeconds(10);

    [DataField]
    public List<EntProtoId> Recipes = new()
    {
        "STProstheticLeftArm",
        "STProstheticRightArm",
        "STProstheticLeftLeg",
        "STProstheticRightLeg",
    };
}

[Serializable, NetSerializable]
public enum BioprinterUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum BioprinterVisuals : byte
{
    Working,
}

[Serializable, NetSerializable]
public sealed class BioprinterPrintMsg(string protoId) : BoundUserInterfaceMessage
{
    public readonly string ProtoId = protoId;
}

[Serializable, NetSerializable]
public sealed class BioprinterEjectMsg : BoundUserInterfaceMessage;
