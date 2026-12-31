using Robust.Shared.GameStates;

namespace Content.Shared._Stories.Hijack;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(DeleteOnHijackSystem))]
public sealed partial class DeleteOnHijackComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool OnStart;
}
