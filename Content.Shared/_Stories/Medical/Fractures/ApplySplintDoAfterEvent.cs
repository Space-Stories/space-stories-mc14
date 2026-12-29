using Content.Shared._Stories.Medical.BodyZones;
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._Stories.Medical.Fractures;

[Serializable, NetSerializable]
public sealed partial class ApplySplintDoAfterEvent : SimpleDoAfterEvent
{
    public BodyZone Zone;
}
