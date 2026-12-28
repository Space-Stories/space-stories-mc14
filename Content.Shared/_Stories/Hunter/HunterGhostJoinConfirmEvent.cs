using Robust.Shared.Serialization;

namespace Content.Shared._Stories.Hunter;

/// <summary>
/// Marker event fired when a ghost confirms joining the hunt.
/// The user ID is stored on the component.
/// </summary>
[Serializable]
[NetSerializable]
public sealed class HunterGhostJoinConfirmEvent : EntityEventArgs
{
}
