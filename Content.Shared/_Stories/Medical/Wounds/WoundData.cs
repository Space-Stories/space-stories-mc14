using Content.Shared.FixedPoint;
using Robust.Shared.Serialization;

namespace Content.Shared._Stories.Medical.Wounds;

[Serializable, NetSerializable]
public enum WoundKind : byte
{
    Cut,
    Bruise,
    Burn,
    InternalBleeding,
    LostLimb
}

[Serializable, NetSerializable]
public enum WoundType : byte
{
    Brute = 0,
    Burn,
    Surgery
}

[DataRecord]
[Serializable, NetSerializable]
public partial record struct LimbWoundEntry(
    WoundKind Kind,
    FixedPoint2 Damage,
    int Amount,
    bool Treated,
    TimeSpan CreatedAt
);

public static class WoundHelper
{
    public static FixedPoint2 GetAutohealCutoff(WoundKind kind)
    {
        return kind == WoundKind.Bruise ? FixedPoint2.New(30) : FixedPoint2.New(15);
    }

    public static int GetWoundStage(WoundKind kind, FixedPoint2 damagePerWound)
    {
        return kind switch
        {
            WoundKind.Cut => damagePerWound.Int() switch
            {
                >= 70 => 5,
                >= 60 => 4,
                >= 50 => 3,
                >= 25 => 2,
                >= 15 => 1,
                _ => 0
            },
            WoundKind.Bruise => damagePerWound.Int() switch
            {
                >= 80 => 5,
                >= 50 => 4,
                >= 30 => 3,
                >= 20 => 2,
                >= 10 => 1,
                _ => 0
            },
            WoundKind.Burn => damagePerWound.Int() switch
            {
                >= 50 => 4,
                >= 40 => 3,
                >= 30 => 2,
                >= 15 => 1,
                _ => 0
            },
            _ => 0
        };
    }
}
