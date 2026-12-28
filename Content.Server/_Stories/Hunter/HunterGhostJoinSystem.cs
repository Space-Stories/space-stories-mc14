using System.Linq;
using Content.Server.GameTicking;
using Content.Server.Spawners.Components;
using Content.Shared._RMC14.Dialog;
using Content.Shared._Stories.Hunter;
using Content.Shared._Stories.Hunter.Profiles;
using Content.Shared.Actions;
using Content.Shared.GameTicking;
using Content.Shared.Ghost;
using Content.Shared.Inventory;
using Content.Shared.Mind;
using Content.Shared.Popups;
using Robust.Server.Player;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Stories.Hunter;

// Ghost "Join the Hunt": whitelisted ghosts get the button while a hunt is running
public sealed partial class HunterGhostJoinSystem : EntitySystem
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan MaxJoinTime = TimeSpan.FromMinutes(15);

    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private DialogSystem _dialog = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private HunterSystem _hunter = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private ILogManager _logManager = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private GameTicker _ticker = default!;

    private readonly HashSet<NetUserId> _hunterThisRound = new();
    private TimeSpan _nextRefresh;
    private ISawmill _sawmill = default!;

    public override void Initialize()
    {
        _sawmill = _logManager.GetSawmill("hunter.ghost-join");
        base.Initialize();

        SubscribeLocalEvent<HunterGhostJoinComponent, HunterGhostJoinActionEvent>(OnJoinHuntAction);
        SubscribeLocalEvent<HunterGhostJoinComponent, HunterGhostJoinConfirmEvent>(OnJoinHuntConfirm);
        SubscribeLocalEvent<HunterGhostJoinComponent, ComponentShutdown>(OnShutdown);

        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
    }

    public override void Update(float frameTime)
    {
        if (_timing.CurTime < _nextRefresh)
            return;

        _nextRefresh = _timing.CurTime + RefreshInterval;

        // Collect ghost UIDs first to avoid modifying collection during enumeration
        var ghosts = new List<(EntityUid Ghost, ICommonSession Session)>();
        var query = EntityQueryEnumerator<GhostComponent, ActorComponent>();
        while (query.MoveNext(out var ghost, out _, out var actor))
        {
            ghosts.Add((ghost, actor.PlayerSession));
        }

        foreach (var (ghost, session) in ghosts)
        {
            Refresh(ghost, session);
        }
    }

    public void Refresh(EntityUid ghost, ICommonSession session)
    {
        var show = _hunter.IsHuntRound
                   && !_hunterThisRound.Contains(session.UserId)
                   && CanJoin(ghost, session);
        var has = HasComp<HunterGhostJoinComponent>(ghost);
        if (show == has)
            return;

        if (!show)
        {
            RemComp<HunterGhostJoinComponent>(ghost);
            return;
        }

        var comp = EnsureComp<HunterGhostJoinComponent>(ghost);
        _actions.AddAction(ghost, ref comp.Action, comp.ActionId);
        Dirty(ghost, comp);
    }

    private bool TryGetSessionFromGhost(EntityUid ghost, out ICommonSession session)
    {
        session = null!;

        if (TryComp<ActorComponent>(ghost, out var actor))
        {
            session = actor.PlayerSession;
            return true;
        }

        return false;
    }

    private bool CanJoin(EntityUid ghost, ICommonSession session)
    {
        // Check time limit
        if (TryComp<GhostComponent>(ghost, out var ghostComp) && ghostComp.TimeOfDeath != TimeSpan.Zero)
        {
            var timeSinceDeath = _timing.CurTime - ghostComp.TimeOfDeath;
            if (timeSinceDeath > MaxJoinTime)
                return false;
        }

        return true;
    }

    private void OnShutdown(Entity<HunterGhostJoinComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Action is { } action)
            _actions.RemoveAction(ent.Owner, action);
    }

    private void OnJoinHuntAction(Entity<HunterGhostJoinComponent> ent, ref HunterGhostJoinActionEvent args)
    {
        args.Handled = true;

        // Get session from ghost entity (works for both admin and regular ghosts)
        if (!TryGetSessionFromGhost(ent.Owner, out var session))
        {
            _popup.PopupEntity(Loc.GetString("st-hunter-join-failed-error"), ent.Owner, ent.Owner, PopupType.MediumCaution);
            return;
        }

        var userId = session.UserId;

        // Check if already a hunter this round
        if (_hunterThisRound.Contains(userId))
        {
            _popup.PopupEntity(Loc.GetString("st-hunter-ghost-join-already"), ent.Owner, ent.Owner, PopupType.MediumCaution);
            return;
        }

        // Get profile
        var profile = _hunter.PrefsManager.GetHunterProfile(userId);
        if (profile == null)
        {
            _popup.PopupEntity(Loc.GetString("st-hunter-join-failed-no-profile"), ent.Owner, ent.Owner, PopupType.MediumCaution);
            return;
        }

        // Check whitelist
        if (!_hunter.ValidateHunterStatus(session, profile.Status))
        {
            _popup.PopupEntity(Loc.GetString("st-hunter-join-failed-status-whitelist"), ent.Owner, ent.Owner, PopupType.MediumCaution);
            return;
        }

        // Check time limit
        if (!TryCheckTimeLimit(ent.Owner, session))
            return;

        // Check slots
        _hunter.CalculateSlots(out var maxBase, out var maxSponsor);
        var isSponsor = _hunter.SponsorsManager.TryGetInfo(userId, out var sponsorInfo) && sponsorInfo.CanPlayHunter;
        var hasSlot = _hunter.CurrentHunters < maxBase
                   || (isSponsor && _hunter.CurrentSponsorHunters < maxSponsor);

        if (!hasSlot)
        {
            _popup.PopupEntity(Loc.GetString("st-hunter-join-failed-no-slots"), ent.Owner, ent.Owner, PopupType.MediumCaution);
            return;
        }

        // Store the user ID on the component so OnJoinHuntConfirm can read it
        ent.Comp.PendingUserId = userId;

        // Show confirmation dialog
        var rank = profile.Status;
        _dialog.OpenConfirmation(
            ent.Owner,
            ent.Owner,
            Loc.GetString("st-hunter-ghost-join-title"),
            Loc.GetString("st-hunter-ghost-join-confirm", ("rank", Loc.GetString($"st-hunter-status-{rank.ToString().ToLower()}"))),
            new HunterGhostJoinConfirmEvent());
    }

    private bool TryCheckTimeLimit(EntityUid ghost, ICommonSession session)
    {
        if (!TryComp<GhostComponent>(ghost, out var ghostComp) || ghostComp.TimeOfDeath == TimeSpan.Zero)
            return true;

        var timeSinceDeath = _timing.CurTime - ghostComp.TimeOfDeath;
        if (timeSinceDeath > MaxJoinTime)
        {
            _popup.PopupEntity(
                Loc.GetString("st-hunter-join-failed-time-limit"),
                ghost, ghost, PopupType.MediumCaution);
            return false;
        }

        return true;
    }

    private void OnJoinHuntConfirm(EntityUid uid, HunterGhostJoinComponent comp, HunterGhostJoinConfirmEvent args)
    {
        var userId = comp.PendingUserId;

        // Double-check hunt is still running
        if (!_hunter.IsHuntRound)
        {
            _popup.PopupEntity(Loc.GetString("st-hunter-join-failed-not-hunt-round"), uid, uid, PopupType.MediumCaution);
            return;
        }

        // Find the session
        if (!_playerManager.TryGetSessionById(userId, out var session))
        {
            _sawmill.Warning($"Session not found for userId {userId} on ghost join confirm");
            return;
        }

        if (!HasComp<GhostComponent>(uid))
        {
            _sawmill.Warning($"Ghost component missing for uid {uid} on ghost join confirm");
            return;
        }

        // Get profile again
        var profile = _hunter.PrefsManager.GetHunterProfile(userId);
        if (profile == null)
        {
            _popup.PopupEntity(Loc.GetString("st-hunter-join-failed-no-profile"), uid, uid, PopupType.MediumCaution);
            return;
        }

        // Check time limit again
        if (!TryCheckTimeLimit(uid, session))
            return;

        // Check slots again
        _hunter.CalculateSlots(out var maxBase, out var maxSponsor);
        var isSponsor = _hunter.SponsorsManager.TryGetInfo(userId, out var sponsorInfo) && sponsorInfo.CanPlayHunter;
        var usedSponsorSlot = false;

        if (_hunter.CurrentHunters < maxBase)
        {
            usedSponsorSlot = false;
        }
        else if (isSponsor && _hunter.CurrentSponsorHunters < maxSponsor)
        {
            usedSponsorSlot = true;
        }
        else
        {
            _popup.PopupEntity(Loc.GetString("st-hunter-join-failed-no-slots"), uid, uid, PopupType.MediumCaution);
            return;
        }

        // Track this player as a hunter this round
        _hunterThisRound.Add(userId);

        // Spawn the hunter
        SpawnHunterFromGhost(uid, profile, session, usedSponsorSlot);
    }

    private void SpawnHunterFromGhost(EntityUid ghostUid, HunterProfile profile, ICommonSession session, bool usedSponsorSlot)
    {
        try
        {
            // Load the hunter ship map if it's not already loaded
            _hunter.LoadHunterMap();

            var mapUid = _hunter.HunterShipMapUid;
            if (mapUid == null || !Exists(mapUid.Value))
            {
                _sawmill.Error("Hunter ship map not loaded!");
                _popup.PopupEntity(Loc.GetString("st-hunter-join-failed-error"), ghostUid, ghostUid, PopupType.MediumCaution);
                return;
            }

            // Find spawn points on the hunter ship
            var spawnPoints = new List<EntityCoordinates>();
            var query = EntityQueryEnumerator<SpawnPointComponent, TransformComponent>();
            while (query.MoveNext(out _, out var spawnPoint, out var xform))
            {
                if (spawnPoint.Job?.Id == "STHunter" && xform.MapUid == mapUid)
                    spawnPoints.Add(xform.Coordinates);
            }

            if (spawnPoints.Count == 0)
            {
                var protoQuery = EntityQueryEnumerator<MetaDataComponent, TransformComponent>();
                while (protoQuery.MoveNext(out _, out var meta, out var xform))
                {
                    if (meta.EntityPrototype?.ID == "STSpawnPointHunter" && xform.MapUid == mapUid)
                        spawnPoints.Add(xform.Coordinates);
                }
            }

            if (spawnPoints.Count == 0)
            {
                _sawmill.Error("No hunter spawn points found on the ship map!");
                _popup.PopupEntity(Loc.GetString("st-hunter-join-failed-error"), ghostUid, ghostUid, PopupType.MediumCaution);
                return;
            }

            var spawnLoc = _random.Pick(spawnPoints);
            var mob = _hunter.SpawningSystem.SpawnHunter(spawnLoc, profile, session);

            // Track hunter count
            if (usedSponsorSlot)
                _hunter.CurrentSponsorHunters++;
            else
                _hunter.CurrentHunters++;

            // Transfer mind to the new body
            var mind = _mind.GetMind(session.UserId);
            if (mind.HasValue)
                _mind.TransferTo(mind.Value, mob);

            // Join the game
            _ticker.PlayerJoinGame(session);

            _sawmill.Info($"Ghost {session.Name} joined as hunter {profile.Status}");
        }
        catch (Exception e)
        {
            _sawmill.Error($"Exception during ghost join as hunter: {e}");
            _popup.PopupEntity(Loc.GetString("st-hunter-join-failed-error"), ghostUid, ghostUid, PopupType.MediumCaution);
        }
    }

    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        _hunterThisRound.Clear();
    }
}
