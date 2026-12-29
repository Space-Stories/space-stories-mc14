using Robust.Shared.Serialization;

namespace Content.Shared._Stories.Medical.BodyZones;

[Serializable, NetSerializable]
public enum BodyZone : byte
{
    Chest,
    Groin,
    Head,
    Eyes,
    Mouth,
    LeftArm,
    RightArm,
    LeftHand,
    RightHand,
    LeftLeg,
    RightLeg,
    LeftFoot,
    RightFoot
}

[Flags, Serializable, NetSerializable]
public enum BodyZoneFlags : ushort
{
    None = 0,
    Chest = 1 << 0,
    Groin = 1 << 1,
    Head = 1 << 2,
    LeftArm = 1 << 3,
    RightArm = 1 << 4,
    LeftHand = 1 << 5,
    RightHand = 1 << 6,
    LeftLeg = 1 << 7,
    RightLeg = 1 << 8,
    LeftFoot = 1 << 9,
    RightFoot = 1 << 10,
    Eyes = 1 << 11,
    Mouth = 1 << 12,
    Arms = LeftArm | RightArm,
    Hands = LeftHand | RightHand,
    Legs = LeftLeg | RightLeg,
    Feet = LeftFoot | RightFoot,
    FullBody = Chest | Groin | Head | Arms | Hands | Legs | Feet | Eyes | Mouth
}

[Flags, Serializable, NetSerializable]
public enum LimbStatusFlags : ushort
{
    None = 0,
    Organic = 1 << 0,
    Robot = 1 << 1,
    Synthskin = 1 << 2,
    Destroyed = 1 << 3,
    Amputated = 1 << 4,
    Broken = 1 << 5,
    Splinted = 1 << 6,
    SplintedIndestructible = 1 << 7,
    ThirdDegreeBurns = 1 << 8,
    Eschar = 1 << 9,
    UncalibratedProsthetic = 1 << 10,
    Mutated = 1 << 11
}
