using Content.Shared._Stories.Medical.Bleeding;
using Content.Shared._Stories.Medical.BodyZones;
using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Shared._Stories.Medical.Chemistry;

public sealed partial class StopInternalBleedingEffect : EntityEffect
{
    [DataField]
    public float Chance = 0.25f;

    protected override string ReagentEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
    {
        return Loc.GetString(
            "st-reagent-effect-stop-internal-bleeding",
            ("chance", (int) MathF.Round(Chance * 100f)));
    }

    public override void Effect(EntityEffectBaseArgs args)
    {
        var bodySys = args.EntityManager.EntitySysManager.GetEntitySystem<LocalizedBodySystem>();
        var bleedSys = args.EntityManager.EntitySysManager.GetEntitySystem<BleedingSystem>();
        var random = IoCManager.Resolve<IRobustRandom>();

        var limbs = new List<Entity<LimbDamageComponent>>();
        bodySys.GetLimbs(args.TargetEntity, limbs);

        foreach (var limb in limbs)
        {
            if (!args.EntityManager.TryGetComponent<LimbBleedingComponent>(limb, out var bleed) ||
                bleed.InternalLoss <= 0f)
            {
                continue;
            }

            if (random.Prob(Chance))
                bleedSys.StopInternalBleeding(limb.Owner);
            break;
        }
    }
}
