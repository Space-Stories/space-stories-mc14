using System.Numerics;
using Robust.Shared.GameStates;

namespace Content.Shared._Stories.Explosion;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(ExplosionBoundsPushbackSystem))]
public sealed partial class ExplosionBoundsPushbackComponent : Component
{
    [DataField, AutoNetworkedField]
    public Vector2 OriginWorldPosition;

    [DataField, AutoNetworkedField]
    public TimeSpan EndTime;

    [DataField, AutoNetworkedField]
    public bool PushingBack;

    [DataField, AutoNetworkedField]
    public float Speed = 14f;
}
