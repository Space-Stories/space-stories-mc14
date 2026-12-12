using Robust.Shared.GameStates;

namespace Content.Shared._Stories.Weapons.Melee.STHarpoon;

/// <summary>
/// Marker component for STHarpoon weapon. Used to distinguish harpoon from other weapons in event handlers.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class STHarpoonComponent : Component
{
}
