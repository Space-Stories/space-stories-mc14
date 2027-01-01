using Robust.Shared.GameObjects;

namespace Content.Shared._Stories.Hunter.Falcon;

/// <summary>
/// Event raised to find a FalconDrone by its controller entity.
/// </summary>
public sealed class GetFalconDroneByControllerEvent
{
    public EntityUid Controller;
    public EntityUid Drone = EntityUid.Invalid;

    public GetFalconDroneByControllerEvent(EntityUid controller)
    {
        Controller = controller;
    }
}
