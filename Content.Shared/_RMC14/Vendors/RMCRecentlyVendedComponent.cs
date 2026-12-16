using Robust.Shared.GameStates;

namespace Content.Shared._RMC14.Vendors;

// Stories-FixDeletedEntityRef-Start
[RegisterComponent, NetworkedComponent]
// Stories-FixDeletedEntityRef-End
[Access(typeof(SharedCMAutomatedVendorSystem))]
public sealed partial class RMCRecentlyVendedComponent : Component
{
    // Stories-FixDeletedEntityRef-Start
    [DataField]
    // Stories-FixDeletedEntityRef-End
    public HashSet<EntityUid> PreventCollide = new();
}
