using System.Numerics;
using Robust.Shared.GameStates;

namespace Content.Shared._Stories.GhostSpectate;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
[Access(typeof(SharedGhostSpectateSystem), Other = AccessPermissions.Read)]
public sealed partial class GhostSpectateComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid? Target;

    public bool PreviousDrawFov;
    public bool PreviousDrawLight;
    public Vector2 PreviousTargetZoom = Vector2.One;
    public EntityUid? SubscribedRelay;
}
