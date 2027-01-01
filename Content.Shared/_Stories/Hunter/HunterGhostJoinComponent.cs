using Content.Shared.Actions;
using Robust.Shared.GameStates;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Shared._Stories.Hunter;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class HunterGhostJoinComponent : Component
{
    [DataField]
    public EntProtoId ActionId = "STActionGhostJoinHunter";

    [DataField, AutoNetworkedField]
    public EntityUid? Action;

    [DataField, AutoNetworkedField]
    public NetUserId PendingUserId;
}
