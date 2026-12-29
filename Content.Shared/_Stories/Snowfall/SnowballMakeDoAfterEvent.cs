using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._Stories.Snowfall;

[Serializable, NetSerializable]
public sealed partial class SnowballMakeDoAfterEvent : SimpleDoAfterEvent;
