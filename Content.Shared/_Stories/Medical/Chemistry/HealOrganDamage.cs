using Content.Shared._Stories.Medical.Organs;
using Content.Shared.Body.Systems;
using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Shared._Stories.Medical.Chemistry;

public sealed partial class HealOrganDamage : EntityEffect
{
    [DataField]
    public OrganKind? Organ;

    [DataField]
    public float Amount = 1f;

    protected override string ReagentEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
    {
        return Organ is { } kind
            ? Loc.GetString(
                "st-reagent-effect-heal-organ-specific",
                ("amount", Amount),
                ("organ", Loc.GetString($"st-organ-name-{kind.ToString().ToLowerInvariant()}")))
            : Loc.GetString("st-reagent-effect-heal-organ-any", ("amount", Amount));
    }

    public override void Effect(EntityEffectBaseArgs args)
    {
        var bodySys = args.EntityManager.EntitySysManager.GetEntitySystem<SharedBodySystem>();
        var organSys = args.EntityManager.EntitySysManager.GetEntitySystem<OrganDamageSystem>();

        var amount = Amount;
        if (args is EntityEffectReagentArgs reagentArgs)
            amount *= reagentArgs.Scale.Float();

        foreach (var (organId, _) in bodySys.GetBodyOrgans(args.TargetEntity))
        {
            if (!args.EntityManager.TryGetComponent<OrganDamageComponent>(organId, out var organ) || organ.Damage <= 0f)
                continue;

            if (Organ is { } kind && organ.Kind != kind)
                continue;

            organSys.RepairOrgan(args.TargetEntity, (organId, organ), amount);
            break;
        }
    }
}
