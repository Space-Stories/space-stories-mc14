namespace Content.Shared._Stories.Medical.Damage;

public static class MedicalArmorHelper
{
    public static float CalculateInternalDamageReduction(
        float damage,
        float armor,
        float penetration,
        float currentLimbDamage,
        float maxLimbDamage)
    {
        if (damage <= 0f)
            return 0f;

        var effArmor = armor - (penetration > 0f || armor > 0f ? penetration : 0f);
        var integrity = maxLimbDamage > 0f
            ? Math.Clamp((maxLimbDamage - currentLimbDamage) / maxLimbDamage, 0f, 1f)
            : 1f;

        if (effArmor <= 0f)
            return damage;

        var armorEffect = 0.1f * integrity;
        var deflection = MathF.Pow(1f + armorEffect, effArmor / 5f);
        var reduced = damage / deflection;

        if (reduced < effArmor * integrity)
            return 0f;

        return reduced;
    }
}
