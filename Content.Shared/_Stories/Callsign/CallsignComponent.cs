using Robust.Shared.GameStates;

namespace Content.Shared._Stories.Callsign;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(CallsignSystem))]
public sealed partial class CallsignComponent : Component
{
    [DataField, AutoNetworkedField]
    public string Callsign = string.Empty;

    [DataField, AutoNetworkedField]
    public bool IsColonist;

    [DataField, AutoNetworkedField]
    public string ColonyId = string.Empty;
}
