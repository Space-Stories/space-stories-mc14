using System.Numerics;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._RMC14.Xenonids.Gorilla;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
[Access(typeof(XenoGorillaSystem))]
public sealed partial class XenoGorillaDashingComponent : Component
{
    [DataField, AutoNetworkedField]
    public MapCoordinates Origin;

    [DataField, AutoNetworkedField]
    public Vector2 Direction;

    [DataField, AutoNetworkedField]
    public float Distance;

    [DataField, AutoNetworkedField]
    public float CurrentSpeed;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan EndAt;

    [DataField, AutoNetworkedField]
    public bool Hit;

    [DataField, AutoNetworkedField]
    public bool GrabArmed;

    // Client-only guard: stop predicted dash movement without removing the networked component locally.
    public bool ClientStopped;

    // Server-only: remember an obstacle-slam immunity that existed before the dash started.
    public bool HadSlamImmunity;
    public TimeSpan? PreviousSlamImmuneExpireAt;
}
