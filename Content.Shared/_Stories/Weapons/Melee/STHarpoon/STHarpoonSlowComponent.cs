using Robust.Shared.GameStates;

namespace Content.Shared._Stories.Weapons.Melee.STHarpoon;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class STHarpoonSlowComponent : Component
{
    /// <summary>
    /// When the slow effect expires.
    /// </summary>
    [DataField, AutoNetworkedField]
    public TimeSpan ExpiresAt;
}
