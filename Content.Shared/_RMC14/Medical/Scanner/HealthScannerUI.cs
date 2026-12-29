using Content.Shared.Chemistry.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._RMC14.Medical.Scanner;

/// <summary>
///     Pure scan state — no BUI dependency. Used by body scanner snapshots, stored medical
///     records, and as the payload inside <see cref="HealthScannerBuiState"/>.
/// </summary>
[DataRecord, Serializable, NetSerializable]
public readonly partial record struct HealthScanState(
    NetEntity Target,
    MobState State,
    DamageSpecifier Damage,
    bool HasUntreatedBrute, // Stories-NewMed
    bool HasUntreatedBurn, // Stories-NewMed
    FixedPoint2 Blood,
    FixedPoint2 MaxBlood,
    float? Temperature,
    string Pulse,
    Solution? Chemicals,
    bool Bleeding,
    HealthScanDetailLevel DetailLevel,
    bool UnpredictedTemperature,
    // Stories-NewMed-Start
    string? BloodType = null,
    string? PainLevel = null,
    bool InPainCrit = false,
    bool HeartBroken = false,
    bool LungRuptured = false,
    List<HealthScanLimbEntry>? Limbs = null,
    List<HealthScanOrganEntry>? Organs = null
    // Stories-NewMed-End
);

// Stories-NewMed-Start
[DataRecord, Serializable, NetSerializable]
public readonly partial record struct HealthScanLimbEntry(
    string Name,
    FixedPoint2 Brute,
    FixedPoint2 Burn,
    bool Bandaged,
    bool Salved,
    bool Missing,
    bool Bleeding,
    bool InternalBleeding,
    bool Broken,
    bool Splinted,
    bool ThirdDegreeBurns,
    bool Eschar,
    bool Robotic,
    bool UncalibratedProsthetic,
    bool OpenIncision,
    int EmbeddedCount
);

[DataRecord, Serializable, NetSerializable]
public readonly partial record struct HealthScanOrganEntry(
    string Name,
    float Damage,
    string Status,
    bool Robotic
);
// Stories-NewMed-End

/// <summary>
///     Thin BUI wrapper around <see cref="HealthScanState"/> for the health analyzer live-update path.
/// </summary>
[Serializable, NetSerializable]
public sealed class HealthScannerBuiState(HealthScanState scanState) : BoundUserInterfaceState
{
    public readonly HealthScanState ScanState = scanState;
}

[Serializable, NetSerializable]
public enum HealthScannerUIKey
{
    Key
}

[Serializable, NetSerializable]
public enum HealthScanDetailLevel : byte
{
    HealthAnalyzer = 0,
    BodyScan = 1,
    Full = 2,
}
