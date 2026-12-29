using Content.Shared._Stories.Medical.BodyZones;
using Robust.Shared.Serialization;

namespace Content.Shared._Stories.Medical.Targeting;

[Serializable, NetSerializable]
public sealed class SetTargetZoneEvent(BodyZone zone) : EntityEventArgs
{
    public BodyZone Zone { get; } = zone;
}
