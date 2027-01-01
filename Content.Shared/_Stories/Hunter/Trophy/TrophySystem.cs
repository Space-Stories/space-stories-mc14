using Content.Shared.Interaction;
using Content.Shared._RMC14.Marines.Skills;
using Content.Shared._RMC14.Xenonids;
using Content.Shared.DoAfter;
using Content.Shared.Kitchen.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Stories.Hunter.Trophy;

public sealed class TrophySystem : EntitySystem
{
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly SkillsSystem _skills = default!;

    private const float TrophyHarvestTime = 3f;
    private static readonly EntProtoId<SkillDefinitionComponent> SurgerySkill = "RMCSkillSurgery";
    private const int RequiredSurgeryLevel = 2;
    private static readonly Dictionary<ProtoId<JobPrototype>, EntProtoId> XenoToTrophy = new()
    {
        // Tier 1
        { "CMXenoDrone", "STTrophyXenoDrone" },
        { "CMXenoRunner", "STTrophyXenoRunner" },
        { "CMXenoSpitter", "STTrophyXenoSpitter" },
        { "CMXenoDefender", "STTrophyXenoDefender" },

        // Tier 2
        { "CMXenoSentinel", "STTrophyXenoSentinnel" },
        { "CMXenoLurker", "STTrophyXenoLurker" },
        { "CMXenoWarrior", "STTrophyXenoWarrior" },
        { "CMXenoCarrier", "STTrophyXenoCarrier" },
        { "CMXenoBurrower", "STTrophyXenoBurrower" },
        { "CMXenoHivelord", "STTrophyXenoHiveLord" },

        // Tier 3
        { "CMXenoRavager", "STTrophyXenoRavager" },
        { "CMXenoPraetorian", "STTrophyXenoPraetorian" },
        { "CMXenoCrusher", "STTrophyXenoCrusher" },
        { "CMXenoBoiler", "STTrophyXenoBoiler" },
        { "RMCXenoDespoiler", "STTrophyXenoDespoiler" },

        // Tier 4
        { "CMXenoQueen", "STTrophyXenoQueen" },
        { "RMCXenoKing", "STTrophyXenoKing" },
        { "STXenoPredalien", "STTrophyXenoPredalien" },
    };

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<TrophyComponent, TrophyDoAfterEvent>(OnTrophyDoAfter);
    }

    private void OnInteractUsing(InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        var user = args.User;
        var used = args.Used;
        var target = args.Target;

        if (!TryComp<SharpComponent>(used, out _))
            return;

        if (!TryComp<XenoComponent>(target, out _))
            return;

        if (!TryComp<MobStateComponent>(target, out var mobState) || mobState.CurrentState != MobState.Dead)
            return;

        if (TryComp<TrophyComponent>(target, out _))
            return;

        if (!TryComp<XenoComponent>(target, out var xeno))
            return;

        if (!XenoToTrophy.TryGetValue(xeno.Role, out var trophyProto))
            return;

        if (!_skills.HasSkill(user, SurgerySkill, RequiredSurgeryLevel))
        {
            _popup.PopupEntity(
                Loc.GetString("stories-trophy-no-surgery-skill"),
                user,
                user);
            return;
        }

        EnsureComp<TrophyComponent>(target);

        var doAfter = new DoAfterArgs(
            EntityManager,
            user,
            TimeSpan.FromSeconds(TrophyHarvestTime),
            new TrophyDoAfterEvent(),
            target,
            target: target,
            used: used)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
            NeedHand = true,
        };

        _doAfter.TryStartDoAfter(doAfter);
        args.Handled = true;
    }

    private void OnTrophyDoAfter(EntityUid uid, TrophyComponent component, DoAfterEvent args)
    {
        if (args.Cancelled)
            return;

        if (!component.TryHarvest())
            return;

        var user = args.Args.User;
        var target = args.Args.Target;

        if (target is null)
            return;

        var targetUid = target.Value;

        if (!TryComp<XenoComponent>(targetUid, out var xeno))
            return;

        if (!XenoToTrophy.TryGetValue(xeno.Role, out var trophyProto))
            return;

        if (!TryComp<MobStateComponent>(targetUid, out var mobState) || mobState.CurrentState != MobState.Dead)
            return;

        Spawn(trophyProto, Transform(targetUid).Coordinates);

        _popup.PopupEntity(
            Loc.GetString("stories-trophy-harvested", ("trophy", trophyProto.Id)),
            user,
            user);

        args.Handled = true;
    }
}

[Serializable, NetSerializable]
public sealed partial class TrophyDoAfterEvent : SimpleDoAfterEvent
{
}
