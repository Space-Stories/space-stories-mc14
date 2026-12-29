using Robust.Shared.GameStates;

namespace Content.Shared._Stories.Medical.Surgery;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class LimbSurgeryStateComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool IncisionOpen;

    [DataField, AutoNetworkedField]
    public bool BleedersClamped;

    [DataField, AutoNetworkedField]
    public bool SkinRetracted;

    [DataField, AutoNetworkedField]
    public bool BoneSawed;

    [DataField, AutoNetworkedField]
    public bool CavityOpen;

    [DataField, AutoNetworkedField]
    public bool BonePrepared;

    [DataField, AutoNetworkedField]
    public bool BoneAligned;

    [DataField, AutoNetworkedField]
    public bool StumpPrepared;

    [DataField, AutoNetworkedField]
    public bool CavityCreated;

    [DataField, AutoNetworkedField]
    public bool HeadReattaching;

    [DataField, AutoNetworkedField]
    public bool HeadConnectionsMended;

    [DataField, AutoNetworkedField]
    public byte CorneaStage;

    [DataField, AutoNetworkedField]
    public byte AmputationStage;

    [DataField, AutoNetworkedField]
    public byte StumpStage;

    [DataField, AutoNetworkedField]
    public byte ProstheticStage;

    public bool IsClean =>
        !IncisionOpen &&
        !BleedersClamped &&
        !SkinRetracted &&
        !BoneSawed &&
        !CavityOpen &&
        !BonePrepared &&
        !BoneAligned &&
        !StumpPrepared &&
        !CavityCreated &&
        !HeadReattaching &&
        !HeadConnectionsMended &&
        CorneaStage == 0 &&
        AmputationStage == 0 &&
        StumpStage == 0 &&
        ProstheticStage == 0;
}
