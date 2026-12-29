using Robust.Shared.Random;

namespace Content.Shared._Stories.Medical.BodyZones;

public static class BodyZoneHelper
{
    public const int TotalPhysicalWeight = 249;

    public static readonly IReadOnlyList<(BodyZone Zone, int Weight)> PhysicalZoneWeights = new (BodyZone, int)[]
    {
        (BodyZone.Chest, 70),
        (BodyZone.Groin, 30),
        (BodyZone.LeftArm, 25),
        (BodyZone.RightArm, 25),
        (BodyZone.LeftLeg, 25),
        (BodyZone.RightLeg, 25),
        (BodyZone.Head, 15),
        (BodyZone.LeftFoot, 10),
        (BodyZone.RightFoot, 10),
        (BodyZone.LeftHand, 7),
        (BodyZone.RightHand, 7)
    };

    public static BodyZone ToPhysicalZone(BodyZone zone)
    {
        return zone switch
        {
            BodyZone.Eyes => BodyZone.Head,
            BodyZone.Mouth => BodyZone.Head,
            _ => zone
        };
    }

    public static BodyZoneFlags ToFlags(BodyZone zone)
    {
        return zone switch
        {
            BodyZone.Chest => BodyZoneFlags.Chest,
            BodyZone.Groin => BodyZoneFlags.Groin,
            BodyZone.Head => BodyZoneFlags.Head,
            BodyZone.Eyes => BodyZoneFlags.Eyes,
            BodyZone.Mouth => BodyZoneFlags.Mouth,
            BodyZone.LeftArm => BodyZoneFlags.LeftArm,
            BodyZone.RightArm => BodyZoneFlags.RightArm,
            BodyZone.LeftHand => BodyZoneFlags.LeftHand,
            BodyZone.RightHand => BodyZoneFlags.RightHand,
            BodyZone.LeftLeg => BodyZoneFlags.LeftLeg,
            BodyZone.RightLeg => BodyZoneFlags.RightLeg,
            BodyZone.LeftFoot => BodyZoneFlags.LeftFoot,
            BodyZone.RightFoot => BodyZoneFlags.RightFoot,
            _ => BodyZoneFlags.None
        };
    }

    public static BodyZone PickRandomZone(IRobustRandom random, BodyZone? exclude = null)
    {
        var totalWeight = TotalPhysicalWeight;
        if (exclude is { } excludedZone)
        {
            var physicalExclude = ToPhysicalZone(excludedZone);
            foreach (var (zone, weight) in PhysicalZoneWeights)
            {
                if (zone == physicalExclude)
                {
                    totalWeight -= weight;
                    break;
                }
            }
        }

        if (totalWeight <= 0)
            return BodyZone.Chest;

        var roll = random.Next(totalWeight);
        var cumulative = 0;
        foreach (var (zone, weight) in PhysicalZoneWeights)
        {
            if (exclude is { } excludedZone2 && zone == ToPhysicalZone(excludedZone2))
                continue;

            cumulative += weight;
            if (roll < cumulative)
                return zone;
        }

        return BodyZone.Chest;
    }

    public static BodyZone RandZone(IRobustRandom random, BodyZone? target, float hitProbability)
    {
        if (target is { } targetZone)
        {
            var physical = ToPhysicalZone(targetZone);
            if (random.Prob(hitProbability))
                return physical;

            return PickRandomZone(random, physical);
        }

        return PickRandomZone(random);
    }

    public static BodyZone RollRandZone(IRobustRandom random, BodyZone aimedZone, float accuracy = 0.75f)
    {
        if (random.Prob(accuracy))
            return ToPhysicalZone(aimedZone);

        return aimedZone switch
        {
            BodyZone.Chest => PickRandomZone(random),
            BodyZone.Head or BodyZone.Eyes or BodyZone.Mouth => random.Prob(0.5f)
                ? BodyZone.Chest
                : (random.Prob(0.5f) ? BodyZone.LeftArm : BodyZone.RightArm),
            BodyZone.Groin => random.Prob(0.6f)
                ? BodyZone.Chest
                : (random.Prob(0.5f) ? BodyZone.LeftLeg : BodyZone.RightLeg),
            BodyZone.LeftArm => random.Prob(0.5f) ? BodyZone.Chest : BodyZone.LeftHand,
            BodyZone.RightArm => random.Prob(0.5f) ? BodyZone.Chest : BodyZone.RightHand,
            BodyZone.LeftHand => random.Prob(0.7f) ? BodyZone.LeftArm : BodyZone.Chest,
            BodyZone.RightHand => random.Prob(0.7f) ? BodyZone.RightArm : BodyZone.Chest,
            BodyZone.LeftLeg => random.Prob(0.5f) ? BodyZone.Groin : BodyZone.LeftFoot,
            BodyZone.RightLeg => random.Prob(0.5f) ? BodyZone.Groin : BodyZone.RightFoot,
            BodyZone.LeftFoot => random.Prob(0.7f) ? BodyZone.LeftLeg : BodyZone.Groin,
            BodyZone.RightFoot => random.Prob(0.7f) ? BodyZone.RightLeg : BodyZone.Groin,
            _ => PickRandomZone(random),
        };
    }
}
