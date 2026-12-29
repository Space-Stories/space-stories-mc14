using Content.Shared._Stories.Medical.Dismemberment;
using Robust.Shared.GameStates;

namespace Content.Shared._Stories.Medical.Wounds;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
[Access(typeof(LimbWoundsSystem), typeof(DismembermentSystem))]
public sealed partial class LimbWoundsComponent : Component
{
    [DataField, AutoNetworkedField]
    public List<LimbWoundEntry> Wounds = new();
}
