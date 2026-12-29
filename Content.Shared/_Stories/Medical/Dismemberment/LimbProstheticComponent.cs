using Content.Shared._Stories.Medical.BodyZones;
using Robust.Shared.GameStates;

namespace Content.Shared._Stories.Medical.Dismemberment;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class LimbProstheticComponent : Component
{
    [DataField, AutoNetworkedField]
    public BodyZone Zone = BodyZone.LeftArm;

    [DataField, AutoNetworkedField]
    public TimeSpan AttachDelay = TimeSpan.FromSeconds(4);
}
