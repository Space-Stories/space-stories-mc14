using Content.Shared._Stories.Medical.BodyZones;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Robust.Shared.Serialization;

namespace Content.Shared._Stories.Medical.Damage;

[Serializable, NetSerializable]
public enum DamageDistribution : byte
{
    Single,
    WeightedRandom,
    SpreadAll
}

public readonly record struct LocalizedDamageContext(
    BodyZone? TargetZone = null,
    DamageDistribution Distribution = DamageDistribution.WeightedRandom,
    bool Sharp = false,
    bool Edge = false,
    bool Chemical = false,
    bool NoLimbLoss = false,
    bool RoboRepair = false
);

[ByRefEvent]
public record struct RouteLocalizedDamageEvent(
    DamageSpecifier Damage,
    LocalizedDamageContext Context,
    EntityUid? Origin,
    EntityUid? Tool,
    bool IgnoreResistances,
    int ArmorPiercing,
    DamageSpecifier? AppliedDelta = null,
    bool Handled = false
);

[ByRefEvent]
public readonly record struct LimbDamagedEvent(
    EntityUid Body,
    Entity<LimbDamageComponent> Limb,
    FixedPoint2 BruteDelta,
    FixedPoint2 BurnDelta,
    LocalizedDamageContext Context,
    EntityUid? Origin,
    EntityUid? Tool,
    FixedPoint2 IncomingBrute = default
);
