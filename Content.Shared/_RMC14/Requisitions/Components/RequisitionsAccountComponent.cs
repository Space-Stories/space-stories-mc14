using Content.Shared._RMC14.Scaling;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._RMC14.Requisitions.Components;

[Serializable, NetSerializable]
public enum RequisitionsBlackMarketStatus
{
    Available,
    LockedOut,
    MendozaDead, // poor guy..
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentPause]
[Access(typeof(SharedRequisitionsSystem))]
public sealed partial class RequisitionsAccountComponent : Component
{
    [DataField]
    public int MaxRequests = 100;

    public int NextRequestNumber = 1;

    public readonly List<RequisitionsRequest> Requests = new();

    [DataField]
    [Access(typeof(SharedRequisitionsSystem), typeof(ScalingSystem))]
    public bool Started;

    [DataField]
    [Access(typeof(SharedRequisitionsSystem), typeof(ScalingSystem))]
    public int Balance;

    /// <summary>
    /// Percentage of paid requisitions returned for their shipping containers and approved invoices.
    /// </summary>
    [DataField]
    public double ShipmentReturnPercent = 9.7;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextGain;

    [DataField]
    public TimeSpan GainEvery = TimeSpan.FromSeconds(30);

    [DataField]
    [Access(typeof(SharedRequisitionsSystem), typeof(ScalingSystem))]
    public int BlackMarketBalance = 5;

    [DataField]
    [Access(typeof(SharedRequisitionsSystem), typeof(ScalingSystem))]
    public int BlackMarketHeat;

    [DataField]
    public int BlackMarketHeatWarningThreshold = 70;

    [DataField]
    [Access(typeof(SharedRequisitionsSystem), typeof(ScalingSystem))]
    public bool BlackMarketHeatDisabled;

    [DataField]
    [Access(typeof(SharedRequisitionsSystem), typeof(ScalingSystem))]
    public bool BlackMarketLockedOut;

    [DataField]
    [Access(typeof(SharedRequisitionsSystem), typeof(ScalingSystem))]
    public bool BlackMarketMendozaDead;

    [DataField]
    [Access(typeof(SharedRequisitionsSystem), typeof(ScalingSystem))]
    public Dictionary<string, int> BlackMarketSoldItems = new();

    // Stories-BlackMarketStock-Start
    [DataField]
    [Access(typeof(SharedRequisitionsSystem), typeof(ScalingSystem))]
    public bool BlackMarketStockInitialized;

    [DataField]
    [Access(typeof(SharedRequisitionsSystem), typeof(ScalingSystem))]
    public Dictionary<EntProtoId, int> BlackMarketStock = new();
    // Stories-BlackMarketStock-End

    [DataField]
    public List<RequisitionsRandomCrates> RandomCrates = new();
}
