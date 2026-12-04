using Robust.Shared.Map;

namespace Content.Shared._RMC14.OrbitalCannon;

[ByRefEvent]
public readonly record struct OrbitalBombardmentImpactEvent(EntityCoordinates Coordinates);
