using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;

namespace Content.Shared._Stories.Medical.Wounds;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(LimbWoundsSystem))]
public sealed partial class LimbSuturesComponent : Component
{
    [DataField, AutoNetworkedField]
    public FixedPoint2 SuturedBrute;

    [DataField, AutoNetworkedField]
    public FixedPoint2 SuturedBurn;
}
