using System.Text.RegularExpressions;
using Content.Server.Mind;
using Content.Server.Roles;
using Content.Shared._RMC14.Chat;
using Content.Shared._RMC14.Dialog;
using Content.Shared._RMC14.Synth;
using Content.Shared._RMC14.Xenocult;
using Content.Shared._RMC14.Xenonids;
using Content.Shared._RMC14.Xenonids.Hive;
using Content.Shared.Access;
using Content.Shared.Access.Components;
using Content.Shared.Actions;
using Content.Shared.Chat;
using Content.Shared.Clothing.Components;
using Content.Shared.DoAfter;
using Content.Shared.Effects;
using Content.Shared.Humanoid;
using Content.Shared.Interaction.Components;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory;
using Content.Shared.Mindshield.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Radio;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Stunnable;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._RMC14.Xenocult;

public sealed class XenocultSystem : EntitySystem
{
    private static readonly EntProtoId HivemindAction = "ActionXenocultHivemind";
    private static readonly EntProtoId EquipmentAction = "ActionXenocultObtainEquipment";
    private static readonly EntProtoId ConvertAction = "ActionXenocultConvert";
    private static readonly EntProtoId PsychicStunAction = "ActionXenocultPsychicStun";
    private static readonly EntProtoId ToggleSlashingAction = "ActionXenocultToggleSlashing";
    // Stories-Xenocult-Start
    private static readonly EntProtoId CultLeaderRobe = "ClothingOuterArmorXenocultLeader";
    // Stories-Xenocult-End
    private static readonly EntProtoId CultRobe = "ClothingOuterArmorXenocult";
    private static readonly EntProtoId CultHood = "ClothingHeadHatXenocultHood";
    private static readonly EntProtoId LeaderRole = "MindRoleXenocultLeader";
    private static readonly EntProtoId MemberRole = "MindRoleXenocultist";
    private static readonly Regex NewLineRegex = new("\n{3,}", RegexOptions.Compiled);

    [Dependency] private readonly SharedActionsSystem _actions = default!;
    [Dependency] private readonly DialogSystem _dialog = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly SharedColorFlashEffectSystem _colorFlash = default!;
    [Dependency] private readonly SharedRMCChatSystem _chat = default!;
    [Dependency] private readonly SharedInteractionSystem _interaction = default!;
    [Dependency] private readonly InventorySystem _inventory = default!;
    [Dependency] private readonly MindSystem _mind = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly RoleSystem _roles = default!;
    [Dependency] private readonly SharedStunSystem _stun = default!;
    [Dependency] private readonly SharedXenoHiveSystem _hives = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<XenocultMemberComponent, ComponentStartup>(OnMemberStartup);
        SubscribeLocalEvent<XenocultMemberComponent, GetAccessTagsEvent>(OnGetAccessTags);
        SubscribeLocalEvent<XenocultMemberComponent, GetDefaultRadioChannelEvent>(OnGetDefaultRadioChannel);
        SubscribeLocalEvent<XenocultMemberComponent, ChatGetPrefixEvent>(OnChatGetPrefix);
        SubscribeLocalEvent<XenocultMemberComponent, XenocultHivemindActionEvent>(OnHivemindAction);
        SubscribeLocalEvent<XenocultMemberComponent, XenocultHivemindInputEvent>(OnHivemindInput);
        SubscribeLocalEvent<XenocultMemberComponent, XenocultObtainEquipmentActionEvent>(OnObtainEquipment);
        SubscribeLocalEvent<XenocultMemberComponent, XenocultConvertActionEvent>(OnConvert);
        SubscribeLocalEvent<XenocultMemberComponent, XenocultConvertDoAfterEvent>(OnConvertDoAfter);
        SubscribeLocalEvent<XenocultMemberComponent, XenocultPsychicStunActionEvent>(OnPsychicStun);
        SubscribeLocalEvent<XenocultHiveControllerComponent, ComponentStartup>(OnControllerStartup);
        SubscribeLocalEvent<XenocultHiveControllerComponent, XenocultToggleSlashingActionEvent>(OnToggleSlashing);
    }

    public bool IsQueenAlive(EntityUid cultist)
    {
        if (!TryComp<XenocultMemberComponent>(cultist, out var member) ||
            member.Hive is not { } hive ||
            !TryComp<HiveComponent>(hive, out var hiveComp) ||
            hiveComp.CurrentQueen is not { } queen ||
            TerminatingOrDeleted(queen))
        {
            return false;
        }

        return _mobState.IsAlive(queen);
    }

    public bool TryAssign(EntityUid target, bool leader)
    {
        if (!TryGetLivingHive(out var hive))
            return false;

        if (HasComp<XenocultMemberComponent>(target))
            return false;

        var member = EnsureComp<XenocultMemberComponent>(target);
        member.Hive = hive;
        member.IsLeader = leader;
        Dirty(target, member);
        GrantActions((target, member));

        if (_mind.TryGetMind(target, out var mindId, out _))
            _roles.MindAddRole(mindId, leader ? LeaderRole : MemberRole);

        SendBriefing(target, leader);
        return true;
    }

    public bool TryAssignToHive(EntityUid target, EntityUid hive, bool leader, bool addMindRole = true)
    {
        if (!HasComp<HiveComponent>(hive) ||
            TerminatingOrDeleted(hive) ||
            HasComp<XenocultMemberComponent>(target))
        {
            return false;
        }

        var member = EnsureComp<XenocultMemberComponent>(target);
        member.Hive = hive;
        member.IsLeader = leader;
        Dirty(target, member);
        GrantActions((target, member));

        if (addMindRole && _mind.TryGetMind(target, out var mindId, out _))
            _roles.MindAddRole(mindId, leader ? LeaderRole : MemberRole);

        SendBriefing(target, leader);
        return true;
    }

    private void OnMemberStartup(Entity<XenocultMemberComponent> ent, ref ComponentStartup args)
    {
        GrantActions(ent);
    }

    private void GrantActions(Entity<XenocultMemberComponent> ent)
    {
        AddAction(ent, HivemindAction);
        AddAction(ent, EquipmentAction);

        if (ent.Comp.IsLeader)
        {
            AddAction(ent, ConvertAction);
            AddAction(ent, PsychicStunAction);
        }
    }

    private void AddAction(Entity<XenocultMemberComponent> ent, EntProtoId action)
    {
        if (ent.Comp.Actions.ContainsKey(action) || _actions.AddAction(ent.Owner, action) is not { } actionEntity)
            return;

        ent.Comp.Actions[action] = actionEntity;
        Dirty(ent);
    }

    private void OnGetAccessTags(Entity<XenocultMemberComponent> ent, ref GetAccessTagsEvent args)
    {
        args.Tags.Add("CMAccessXeno");
    }

    private void OnGetDefaultRadioChannel(Entity<XenocultMemberComponent> ent, ref GetDefaultRadioChannelEvent args)
    {
        if (IsQueenAlive(ent))
            args.Channel = SharedChatSystem.HivemindChannel;
    }

    private void OnChatGetPrefix(Entity<XenocultMemberComponent> ent, ref ChatGetPrefixEvent args)
    {
        if (args.Channel?.ID != SharedChatSystem.HivemindChannel.Id)
            return;

        if (!IsQueenAlive(ent))
            args.Channel = null;
    }

    private void OnHivemindAction(Entity<XenocultMemberComponent> ent, ref XenocultHivemindActionEvent args)
    {
        if (args.Handled || !CanUseAbility(ent))
            return;

        _dialog.OpenInput(ent, ent, Loc.GetString("xenocult-hivemind-prompt"), new XenocultHivemindInputEvent());
        args.Handled = true;
    }

    private void OnHivemindInput(Entity<XenocultMemberComponent> ent, ref XenocultHivemindInputEvent args)
    {
        if (!CanUseAbility(ent))
            return;

        var message = FormattedMessage.RemoveMarkupPermissive(args.Message).Trim();
        if (string.IsNullOrWhiteSpace(message))
            return;

        message = NewLineRegex.Replace(message, "\n\n");
        if (message.Length > 300)
            message = message[..300].Trim();

        message = _chat.SanitizeMessageReplaceWords(ent, message);
        var escapedMessage = FormattedMessage.EscapeText(message);
        var escapedName = FormattedMessage.EscapeText(Name(ent));
        var wrapped = Loc.GetString("xenocult-hivemind-message",
            ("speaker", escapedName),
            ("message", escapedMessage));

        var hive = ent.Comp.Hive;
        var filter = Filter.Empty().AddWhereAttachedEntity(uid =>
            HasComp<XenoComponent>(uid) &&
            _hives.IsMember(uid, hive) ||
            TryComp<XenocultMemberComponent>(uid, out var recipient) &&
            recipient.Hive == hive &&
            IsQueenAlive(uid));

        _chat.ChatMessageToMany(message, wrapped, filter, ChatChannel.Radio, ent,
            recordReplay: true,
            author: CompOrNull<ActorComponent>(ent)?.PlayerSession.UserId);
    }

    private void OnObtainEquipment(Entity<XenocultMemberComponent> ent, ref XenocultObtainEquipmentActionEvent args)
    {
        if (args.Handled || ent.Comp.IsRevealed)
            return;

        // Stories-Xenocult-Start
        var robePrototype = ent.Comp.IsLeader ? CultLeaderRobe : CultRobe;
        var robe = Spawn(robePrototype, Transform(ent).Coordinates);
        // Stories-Xenocult-End
        var hood = Spawn(CultHood, Transform(ent).Coordinates);
        EnsureComp<SelfUnremovableClothingComponent>(robe);
        EnsureComp<SelfUnremovableClothingComponent>(hood);

        var robeEquipped = _inventory.TryEquip(ent, robe, "outerClothing", silent: true, force: true);
        var hoodEquipped = _inventory.TryEquip(ent, hood, "head", silent: true, force: true);
        if (!robeEquipped || !hoodEquipped)
        {
            Log.Error($"Failed to equip Xenocult reveal gear on {ToPrettyString(ent)}.");
            _popup.PopupEntity(Loc.GetString("xenocult-equipment-failed"), ent, ent, PopupType.MediumCaution);
            return;
        }

        ent.Comp.IsRevealed = true;
        Dirty(ent);
        RemoveAction(ent, EquipmentAction);

        var sound = new SoundPathSpecifier("/Audio/_RMC14/Xeno/alien_distantroar_3.ogg");
        _audio.PlayPvs(sound, ent);
        _popup.PopupEntity(Loc.GetString("xenocult-reveal-others", ("user", ent)), ent, Filter.PvsExcept(ent), true, PopupType.Medium);
        _popup.PopupEntity(Loc.GetString("xenocult-reveal-self"), ent, ent, PopupType.Medium);
        args.Handled = true;
    }

    private void RemoveAction(Entity<XenocultMemberComponent> ent, EntProtoId action)
    {
        if (!ent.Comp.Actions.Remove(action, out var actionEntity))
            return;

        _actions.RemoveAction(ent.Owner, actionEntity);
        Dirty(ent);
    }

    private void OnConvert(Entity<XenocultMemberComponent> ent, ref XenocultConvertActionEvent args)
    {
        if (args.Handled || !ent.Comp.IsLeader || !CanUseAbility(ent))
            return;

        if (!IsValidConversionTarget(ent, args.Target, true))
            return;

        var doAfter = new DoAfterArgs(EntityManager, ent, TimeSpan.FromSeconds(5),
            new XenocultConvertDoAfterEvent(), ent, args.Target)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            DistanceThreshold = 2,
            EventTarget = ent,
        };

        if (_doAfter.TryStartDoAfter(doAfter))
            args.Handled = true;
    }

    private void OnConvertDoAfter(Entity<XenocultMemberComponent> ent, ref XenocultConvertDoAfterEvent args)
    {
        if (args.Cancelled || args.Args.Target is not { } target ||
            !ent.Comp.IsLeader ||
            !CanUseAbility(ent) ||
            !IsValidConversionTarget(ent, target, true))
        {
            return;
        }

        if (ent.Comp.Hive is not { } hive || !TryAssignToHive(target, hive, false))
            return;

        var success = Loc.GetString("xenocult-convert-success", ("target", target));
        _popup.PopupEntity(success, ent, Filter.Pvs(ent), true, PopupType.Medium);
        _audio.PlayPvs(new SoundPathSpecifier("/Audio/_RMC14/Xeno/alien_distantroar_3.ogg"), ent);
        _colorFlash.RaiseEffect(Color.Purple, new List<EntityUid> { target }, Filter.Pvs(target));
        _colorFlash.RaiseEffect(Color.Purple, new List<EntityUid> { ent.Owner }, Filter.Pvs(ent.Owner));
        args.Handled = true;
    }

    private bool IsValidConversionTarget(EntityUid leader, EntityUid target, bool popup)
    {
        if (HasComp<MindShieldComponent>(target))
        {
            if (popup)
                _popup.PopupEntity(Loc.GetString("xenocult-mind-protected"), leader, leader, PopupType.MediumCaution);

            return false;
        }

        if (!HasComp<HumanoidAppearanceComponent>(target) ||
            HasComp<XenoComponent>(target) ||
            HasComp<XenocultMemberComponent>(target) ||
            HasComp<SynthComponent>(target) ||
            HasComp<BorgChassisComponent>(target) ||
            !_mobState.IsAlive(target) ||
            !_interaction.InRangeUnobstructed(leader, target, 2f))
        {
            if (popup)
                _popup.PopupEntity(Loc.GetString("xenocult-invalid-target"), leader, leader, PopupType.MediumCaution);

            return false;
        }

        return true;
    }

    private void OnPsychicStun(Entity<XenocultMemberComponent> ent, ref XenocultPsychicStunActionEvent args)
    {
        if (args.Handled || !ent.Comp.IsLeader || !CanUseAbility(ent))
            return;

        var target = args.Target;
        if (!IsValidPsychicTarget(ent, target))
        {
            _popup.PopupEntity(Loc.GetString("xenocult-invalid-target"), ent, ent, PopupType.MediumCaution);
            return;
        }

        var stunTime = TimeSpan.FromSeconds(3.5);
        _stun.TryParalyze(target, stunTime, true);
        _stun.TryKnockdown(target, stunTime, true);
        _audio.PlayPvs(new SoundPathSpecifier("/Audio/_RMC14/Xeno/alien_distantroar_3.ogg"), target);
        _colorFlash.RaiseEffect(Color.Purple, new List<EntityUid> { target }, Filter.Pvs(target));
        _colorFlash.RaiseEffect(Color.Purple, new List<EntityUid> { ent.Owner }, Filter.Pvs(ent.Owner));
        _popup.PopupEntity(Loc.GetString("xenocult-psychic-stun-hit"), target, Filter.Pvs(target), true, PopupType.Medium);
        _actions.StartUseDelay(args.Action.Owner);
        args.Handled = true;
    }

    private bool IsValidPsychicTarget(EntityUid leader, EntityUid target)
    {
        if (target == leader ||
            !HasComp<HumanoidAppearanceComponent>(target) ||
            HasComp<XenoComponent>(target) ||
            HasComp<XenocultMemberComponent>(target) ||
            HasComp<SynthComponent>(target) ||
            HasComp<BorgChassisComponent>(target) ||
            !_mobState.IsAlive(target))
        {
            return false;
        }

        return _interaction.InRangeUnobstructed(leader, target, 6f, collisionMask: CollisionGroup.Opaque);
    }

    private void OnControllerStartup(Entity<XenocultHiveControllerComponent> ent, ref ComponentStartup args)
    {
        _actions.AddAction(ent.Owner, ToggleSlashingAction);
    }

    private void OnToggleSlashing(Entity<XenocultHiveControllerComponent> ent, ref XenocultToggleSlashingActionEvent args)
    {
        if (args.Handled || !_mobState.IsAlive(ent))
            return;

        ent.Comp.RestrictedSlashing = !ent.Comp.RestrictedSlashing;
        Dirty(ent);
        _popup.PopupEntity(
            Loc.GetString(ent.Comp.RestrictedSlashing ? "xenocult-slashing-on" : "xenocult-slashing-off"),
            ent,
            ent,
            PopupType.Medium);
        args.Handled = true;
    }

    private bool CanUseAbility(Entity<XenocultMemberComponent> ent)
    {
        if (IsQueenAlive(ent))
            return true;

        _popup.PopupEntity(Loc.GetString("xenocult-queen-link-lost"), ent, ent, PopupType.MediumCaution);
        return false;
    }

    public bool TryGetLivingHive(out EntityUid hive)
    {
        var query = EntityQueryEnumerator<HiveComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.CurrentQueen is not { } queen || TerminatingOrDeleted(queen) || !_mobState.IsAlive(queen))
                continue;

            hive = uid;
            return true;
        }

        hive = default;
        return false;
    }

    private void SendBriefing(EntityUid target, bool leader)
    {
        if (!TryComp<ActorComponent>(target, out var actor))
            return;

        var briefing = Loc.GetString(leader ? "xenocult-leader-briefing" : "xenocult-member-briefing");
        var wrappedBriefing = Loc.GetString("chat-manager-server-wrap-message", ("message", briefing));
        _chat.ChatMessageToOne(ChatChannel.Server, briefing, wrappedBriefing, default, false,
            actor.PlayerSession.Channel, Color.FromHex("#92a84b"), recordReplay: true);
    }
}
