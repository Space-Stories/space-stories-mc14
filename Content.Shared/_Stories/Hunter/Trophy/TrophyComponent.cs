using Robust.Shared.GameStates;

namespace Content.Shared._Stories.Hunter.Trophy;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class TrophyComponent : Component
{
    [AutoNetworkedField]
    public bool IsHarvested = false;
    public bool TryHarvest()
    {
        if (IsHarvested)
            return false;
        IsHarvested = true;
        return true;
    }
}
