using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._RMC14.Medical.Surgery;

[RegisterComponent, NetworkedComponent]
// Stories-NewMed-Start
[Access(typeof(SharedCMSurgerySystem), typeof(Content.Shared._Stories.Medical.Surgery.OperatingTableSystem))]
public sealed partial class CMOperatingTableComponent : Component
{
    [DataField]
    public EntProtoId StartingTank = "STAnestheticTank";

    [DataField]
    public EntProtoId MaskProto = "STMaskBreathMedical";

    [DataField]
    public string TankContainerId = "st_anes_tank";

    [DataField]
    public byte PatientExamFlags;

    [DataField]
    public TimeSpan NextPopupTime;

    [DataField]
    public EntityUid? SelfBucklePatient;
}
// Stories-NewMed-End
