using Content.Shared._Stories.Medical.BodyZones;
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._Stories.Medical.Dismemberment;

[Serializable, NetSerializable]
public sealed partial class AttachProstheticDoAfterEvent : SimpleDoAfterEvent
{
    public BodyZone Zone;
}
