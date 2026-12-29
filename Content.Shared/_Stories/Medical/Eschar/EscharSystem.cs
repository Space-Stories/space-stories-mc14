using Content.Shared._RMC14.Armor;
using Content.Shared._RMC14.Marines.Skills;
using Content.Shared._Stories.Medical.BodyZones;
using Content.Shared._Stories.Medical.Damage;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Shared._Stories.Medical.Eschar;

public sealed partial class EscharSystem : EntitySystem
{
    private static readonly EntProtoId<SkillDefinitionComponent> EnduranceSkill = "RMCSkillEndurance";

    [Dependency] private CMArmorSystem _armor = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SkillsSystem _skills = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DamageableComponent, LimbDamagedEvent>(OnLimbDamaged);
    }

    private void OnLimbDamaged(Entity<DamageableComponent> ent, ref LimbDamagedEvent args)
    {
        if (!_net.IsServer || args.BurnDelta <= FixedPoint2.Zero)
            return;

        var limb = args.Limb.Comp;
        if ((limb.Status & (LimbStatusFlags.Eschar | LimbStatusFlags.Destroyed | LimbStatusFlags.Amputated | LimbStatusFlags.UncalibratedProsthetic | LimbStatusFlags.Synthskin)) != 0)
            return;

        if (TryComp<MedicalStatusComponent>(args.Body, out var status) && status.NoPermanentDamage)
            return;

        if (limb.Burn <= limb.MinEscharDamage)
            return;

        if (limb.Status.HasFlag(LimbStatusFlags.Robot))
        {
            limb.Status |= LimbStatusFlags.UncalibratedProsthetic;
            Dirty(args.Limb);
            return;
        }

        if (!limb.Status.HasFlag(LimbStatusFlags.ThirdDegreeBurns))
        {
            limb.Status |= LimbStatusFlags.ThirdDegreeBurns;
            Dirty(args.Limb);
        }

        if (_mobState.IsDead(args.Body))
            return;

        _armor.GetZoneArmor(args.Body, limb.Zone, out _, out _, out var bioArmor, out _);
        var endurance = _skills.GetSkill(args.Body, EnduranceSkill);
        var reduced = MedicalArmorHelper.CalculateInternalDamageReduction(
            args.BurnDelta.Float() * 3f,
            bioArmor + endurance * 5f,
            0f,
            limb.Burn.Float(),
            limb.MaxDamage.Float());

        if (_random.Prob(Math.Clamp(reduced / 100f, 0f, 1f)))
        {
            limb.Status |= LimbStatusFlags.Eschar;
            limb.Status &= ~LimbStatusFlags.ThirdDegreeBurns;
            Dirty(args.Limb);
            _movementSpeed.RefreshMovementSpeedModifiers(args.Body);
            _popup.PopupEntity(Loc.GetString("st-eschar-formed"), args.Body, PopupType.MediumCaution);
        }
    }

    public void ClearEschar(Entity<LimbDamageComponent> limb)
    {
        limb.Comp.Status &= ~LimbStatusFlags.Eschar;
        Dirty(limb);
    }

    public void ClearThirdDegreeBurns(Entity<LimbDamageComponent> limb)
    {
        limb.Comp.Status &= ~(LimbStatusFlags.ThirdDegreeBurns | LimbStatusFlags.Eschar);
        Dirty(limb);
    }
}
