using Content.Shared.Actions;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._RMC14.Xenocult;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class XenocultMemberComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid? Hive;

    [DataField, AutoNetworkedField]
    public bool IsLeader;

    [DataField, AutoNetworkedField]
    public bool IsRevealed;

    [DataField]
    public Dictionary<EntProtoId, EntityUid> Actions = new();
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class XenocultHiveControllerComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool RestrictedSlashing = true;
}

public sealed partial class XenocultHivemindActionEvent : InstantActionEvent;

public sealed partial class XenocultObtainEquipmentActionEvent : InstantActionEvent;

public sealed partial class XenocultConvertActionEvent : EntityTargetActionEvent;

public sealed partial class XenocultPsychicStunActionEvent : EntityTargetActionEvent;

public sealed partial class XenocultToggleSlashingActionEvent : InstantActionEvent;
