using Robust.Shared.Serialization;

namespace Content.Shared._Stories.Medical.Surgery;

[Serializable, NetSerializable]
public enum SurgeryToolKind : byte
{
    None = 0,
    Scalpel,
    Hemostat,
    Retractor,
    BoneSaw,
    BoneSetter,
    BoneGel,
    Cautery,
    SurgicalDrill,
    Gauze,
    Ointment,
    Suture,
}

[Serializable, NetSerializable]
public enum SurgeryStepId : byte
{
    OpenIncision,
    ClampBleeders,
    RetractSkin,
    CloseIncision,
    CauterizeIncision,
    FixInternalBleeding,
    MendBones,
    SetBones,
    SealBones,
    SawBones,
    PryRibcage,
    CloseRibcage,
    FixOrgan,
    RemoveShrapnel,
    DebrideEschar,
    GraftBurns,
    AmputateLimb,
    PrepareStump,
    TightenProsthetic,
    CalibrateProsthetic,
    RepairProsthetic,
    RemoveLarva,
    CreateCavity,
    PlaceCavityItem,
    RemoveCavityItem,
    CloseCavity,
    ReattachHead,
    MendHeadConnections,
    CloseHeadReattach,
    SeparateCorneas,
    LiftCorneas,
    OpenEyes,
    MendEyes,
    CloseEyes,
    TreatHematoma,
    RemoveBoneChips,
    RepairRoboticOrgan,
    CutMuscle,
    CloseStumpVeins,
    CloseStump,
}

[Serializable, NetSerializable]
public readonly record struct SurgeryStepOption(
    SurgeryStepId StepId,
    string Name,
    string Description);
