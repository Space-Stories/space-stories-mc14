using Content.Shared._Stories.Medical.BodyZones;
using Content.Shared.DoAfter;
using Robust.Shared.Serialization;

namespace Content.Shared._Stories.Medical.Surgery;

[Serializable, NetSerializable]
public sealed partial class SurgeryDoAfterEvent : SimpleDoAfterEvent
{
    public BodyZone Zone;
    public SurgeryStepId StepId;
}

[Serializable, NetSerializable]
public sealed class OpenSurgeryRadialEvent(
    NetEntity target,
    NetEntity tool,
    BodyZone zone,
    List<SurgeryStepOption> options) : EntityEventArgs
{
    public NetEntity Target { get; } = target;
    public NetEntity Tool { get; } = tool;
    public BodyZone Zone { get; } = zone;
    public List<SurgeryStepOption> Options { get; } = options;
}

[Serializable, NetSerializable]
public sealed class SelectSurgeryStepEvent(
    NetEntity target,
    NetEntity tool,
    BodyZone zone,
    SurgeryStepId stepId) : EntityEventArgs
{
    public NetEntity Target { get; } = target;
    public NetEntity Tool { get; } = tool;
    public BodyZone Zone { get; } = zone;
    public SurgeryStepId StepId { get; } = stepId;
}

[Serializable, NetSerializable]
public sealed class OpenOptableAnesthesiaConfirmEvent(NetEntity table) : EntityEventArgs
{
    public NetEntity Table { get; } = table;
}

[Serializable, NetSerializable]
public sealed class ConfirmOptableAnesthesiaEvent(NetEntity table, bool accept) : EntityEventArgs
{
    public NetEntity Table { get; } = table;
    public bool Accept { get; } = accept;
}
