using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Shared._Stories.Medical.Chemistry;

public sealed partial class ApplyChemEffect : EntityEffect
{
    [DataField(required: true)]
    public ChemEffectFlags Flag;

    [DataField]
    public float Duration = 3f;

    [DataField]
    public float OpiateTolerance;

    protected override string ReagentEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
    {
        return Loc.GetString(
            $"st-reagent-effect-chem-{Flag.ToString().ToLowerInvariant()}",
            ("duration", Duration));
    }

    public override void Effect(EntityEffectBaseArgs args)
    {
        var sys = args.EntityManager.EntitySysManager.GetEntitySystem<MedicalStatusSystem>();
        var scale = args is EntityEffectReagentArgs reagentArgs ? reagentArgs.Scale.Float() : 1f;
        sys.GrantChemEffect(args.TargetEntity, Flag, Duration, OpiateTolerance * scale);
    }
}
