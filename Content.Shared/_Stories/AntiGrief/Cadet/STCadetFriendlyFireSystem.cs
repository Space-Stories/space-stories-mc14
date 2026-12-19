using Content.Shared._RMC14.Marines;
using Content.Shared._RMC14.Weapons.Ranged.IFF;
using Content.Shared._RMC14.Xenonids.Hive;
using Content.Shared.Interaction.Events;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Robust.Shared.Timing;

namespace Content.Shared._Stories.AntiGrief.Cadet;

public sealed class STCadetFriendlyFireSystem : EntitySystem
{
    [Dependency] private readonly GunIFFSystem _gunIff = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly SharedXenoHiveSystem _xenoHive = default!;

    private static readonly TimeSpan PopupCooldown = TimeSpan.FromSeconds(1.5);
    private readonly Dictionary<EntityUid, TimeSpan> _nextPopupTime = new();

    public override void Initialize()
    {
        SubscribeLocalEvent<CadetComponent, AttackAttemptEvent>(OnAttackAttempt);
        SubscribeLocalEvent<CadetComponent, ComponentShutdown>(OnCadetShutdown);
    }

    private void OnCadetShutdown(Entity<CadetComponent> ent, ref ComponentShutdown args)
    {
        _nextPopupTime.Remove(ent.Owner);
    }

    private void OnAttackAttempt(Entity<CadetComponent> ent, ref AttackAttemptEvent args)
    {
        if (args.Cancelled || args.Target is not { } target || target == ent.Owner)
            return;

        if (!args.Disarm && args.Weapon == null)
            return;

        if (!HasComp<MobStateComponent>(target))
            return;

        if (!IsSameFaction(ent.Owner, target))
            return;

        args.Cancel();

        if (!_timing.IsFirstTimePredicted)
            return;

        var curTime = _timing.CurTime;
        if (_nextPopupTime.TryGetValue(ent.Owner, out var nextTime) && curTime < nextTime)
            return;

        _nextPopupTime[ent.Owner] = curTime + PopupCooldown;
        _popup.PopupClient(Loc.GetString("stories-cadet-melee-ff"), ent.Owner, ent.Owner, PopupType.MediumCaution);
    }

    private bool IsSameFaction(EntityUid user, EntityUid target)
    {
        if (_xenoHive.FromSameHive(user, target))
            return true;

        if (HasComp<HiveMemberComponent>(user) || HasComp<HiveMemberComponent>(target))
            return false;

        if (_gunIff.HaveCommonFaction(user, target))
            return true;

        return HasComp<MarineComponent>(user) && HasComp<MarineComponent>(target);
    }
}
