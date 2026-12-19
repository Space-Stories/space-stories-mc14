using Robust.Shared.Localization;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared._RMC14.Requisitions;

[DataDefinition]
[Serializable, NetSerializable]
public sealed partial class RequisitionsEntry
{
    public RequisitionsOrderDetails? Request;

    [DataField]
    public bool Unit;

    public bool Consolidated;

    public List<RequisitionsDeliveryLine> RequestLines = new();

    /// <summary>
    /// Server-assigned returns for paid deliveries. Unset rewards preserve free and random supply rewards.
    /// </summary>
    public int? CrateReturn;

    public int? InvoiceReturn;

    [DataField]
    public LocId? Name;

    [DataField]
    public LocId? Description;

    [DataField]
    public SpriteSpecifier? Icon;

    [DataField(required: true)]
    public int Cost;

    [DataField]
    public bool BlackMarket;

    [DataField]
    public int BlackMarketCost;

    [DataField]
    public int BlackMarketHeat;

    // Stories-BlackMarketStock-Start
    [DataField]
    public int? BlackMarketMinStock;

    [DataField]
    public int? BlackMarketMaxStock;
    // Stories-BlackMarketStock-End

    [DataField(required: true)]
    public EntProtoId Crate;

    [DataField]
    public List<EntProtoId> Entities = new();
}
