using Content.Server.Administration.Managers;
using Content.Server.Chat.Managers;
using Content.Server.GameTicking;
using Content.Server.Station.Systems;
using Content.Shared._Stories.LobbyCaptcha;
using Content.Shared._Stories.SCCVars;
using Content.Shared.GameTicking;
using Content.Shared.Players.PlayTimeTracking;
using Content.Shared.Roles;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._Stories.LobbyCaptcha;

public sealed class STLobbyCaptchaManager
{
    [Dependency] private readonly IAdminManager _adminManager = default!;
    [Dependency] private readonly IChatManager _chatManager = default!;
    [Dependency] private readonly IConfigurationManager _cfg = default!;
    [Dependency] private readonly IEntityManager _entityManager = default!;
    [Dependency] private readonly ILogManager _logManager = default!;
    [Dependency] private readonly IPlayerManager _playerManager = default!;
    [Dependency] private readonly IPrototypeManager _prototypeManager = default!;
    [Dependency] private readonly IServerNetManager _netManager = default!;
    [Dependency] private readonly ISharedPlaytimeManager _playtimeManager = default!;

    private ISawmill _sawmill = default!;
    private readonly HashSet<NetUserId> _verifiedPlayers = new();
    private readonly Dictionary<NetUserId, ActiveCaptcha> _activeChallenges = new();

    public void Initialize()
    {
        _sawmill = _logManager.GetSawmill("lobby_captcha");

        _netManager.RegisterNetMessage<MsgSTCaptchaChallenge>();
        _netManager.RegisterNetMessage<MsgSTCaptchaResponse>(OnCaptchaResponse);
        _netManager.RegisterNetMessage<MsgSTCaptchaRefresh>(OnCaptchaRefresh);
        _netManager.RegisterNetMessage<MsgSTCaptchaResult>();

        _netManager.Disconnect += OnDisconnected;
    }

    private void OnDisconnected(object? sender, NetDisconnectedArgs e)
    {
        _activeChallenges.Remove(e.Channel.UserId);
    }

    public bool NeedsCaptcha(ICommonSession player)
    {
        if (!_cfg.GetCVar(SCCVars.LobbyCaptchaEnabled))
            return false;

        if (_adminManager.IsAdmin(player))
            return false;

        if (_verifiedPlayers.Contains(player.UserId))
            return false;

        var exemptMinutes = _cfg.GetCVar(SCCVars.LobbyCaptchaExemptPlaytimeMinutes);
        if (exemptMinutes > 0)
        {
            var playtimes = _playtimeManager.GetPlayTimes(player);
            if (playtimes.TryGetValue(PlayTimeTrackingShared.TrackerOverall, out var overall) &&
                overall >= TimeSpan.FromMinutes(exemptMinutes))
            {
                _verifiedPlayers.Add(player.UserId);
                return false;
            }
        }

        return true;
    }

    public bool TryRequireCaptchaForReady(ICommonSession player)
    {
        return TryRequireCaptcha(player, PendingJoinAction.ForReady());
    }

    public bool TryRequireCaptchaForLateJoin(ICommonSession player, EntityUid station, string? jobId)
    {
        return TryRequireCaptcha(player, PendingJoinAction.ForLateJoin(station, jobId));
    }

    private bool TryRequireCaptcha(ICommonSession player, PendingJoinAction pendingAction)
    {
        if (!NeedsCaptcha(player))
            return false;

        var timeout = _cfg.GetCVar(SCCVars.LobbyCaptchaTimeoutSeconds);
        if (_activeChallenges.TryGetValue(player.UserId, out var existing) &&
            (DateTime.UtcNow - existing.CreatedAt).TotalSeconds <= timeout)
        {
            existing.PendingAction = pendingAction;
            SendChallenge(player.Channel, existing, isRetry: false);
            return true;
        }

        var captcha = STCaptchaImageGenerator.Generate();
        var challenge = new ActiveCaptcha
        {
            ChallengeId = Guid.NewGuid(),
            Captcha = captcha,
            AttemptsLeft = Math.Max(1, _cfg.GetCVar(SCCVars.LobbyCaptchaMaxAttempts)),
            RefreshesLeft = 5,
            CreatedAt = DateTime.UtcNow,
            LastRefreshAt = DateTime.UtcNow,
            PendingAction = pendingAction,
        };

        _activeChallenges[player.UserId] = challenge;
        SendChallenge(player.Channel, challenge, isRetry: false);
        return true;
    }

    private void OnCaptchaResponse(MsgSTCaptchaResponse msg)
    {
        var userId = msg.MsgChannel.UserId;
        if (!_playerManager.TryGetSessionById(userId, out var session))
            return;

        if (!_activeChallenges.TryGetValue(userId, out var active))
            return;

        if (msg.ChallengeId != active.ChallengeId)
            return;

        var timeout = _cfg.GetCVar(SCCVars.LobbyCaptchaTimeoutSeconds);
        if ((DateTime.UtcNow - active.CreatedAt).TotalSeconds > timeout)
        {
            RegenerateChallenge(active);
            SendChallenge(msg.MsgChannel, active, isRetry: true);
            return;
        }

        var answer = msg.Answer.Trim();
        if (answer.Length > 32)
            answer = answer[..32];

        var elapsedMs = (DateTime.UtcNow - active.CreatedAt).TotalMilliseconds;
        var valid = elapsedMs >= 400 &&
                    string.Equals(answer, active.Captcha.Code, StringComparison.OrdinalIgnoreCase);

        if (valid)
        {
            _activeChallenges.Remove(userId);
            _verifiedPlayers.Add(userId);

            _netManager.ServerSendMessage(new MsgSTCaptchaResult { Success = true }, msg.MsgChannel);
            ResumePendingJoin(session, active.PendingAction);
            return;
        }

        active.AttemptsLeft--;
        if (active.AttemptsLeft <= 0)
        {
            _activeChallenges.Remove(userId);
            _sawmill.Warning($"Player {session.Name} ({userId}) failed lobby captcha and was kicked.");
            _chatManager.SendAdminAlert(Loc.GetString("stories-captcha-failed-alert", ("player", session.Name)));
            session.Channel.Disconnect(Loc.GetString("stories-captcha-failed-kick"));
            return;
        }

        RegenerateChallenge(active);
        SendChallenge(msg.MsgChannel, active, isRetry: true);
    }

    private void OnCaptchaRefresh(MsgSTCaptchaRefresh msg)
    {
        var userId = msg.MsgChannel.UserId;
        if (!_activeChallenges.TryGetValue(userId, out var active))
            return;

        if (msg.ChallengeId != active.ChallengeId)
            return;

        if (active.RefreshesLeft <= 0)
            return;

        if ((DateTime.UtcNow - active.LastRefreshAt).TotalSeconds < 1.0)
            return;

        active.RefreshesLeft--;
        active.LastRefreshAt = DateTime.UtcNow;
        RegenerateChallenge(active);
        SendChallenge(msg.MsgChannel, active, isRetry: false);
    }

    private void ResumePendingJoin(ICommonSession session, PendingJoinAction action)
    {
        if (!_entityManager.TrySystem<GameTicker>(out var ticker))
            return;

        if (action.IsReady)
        {
            if (ticker.RunLevel == GameRunLevel.PreRoundLobby)
                ticker.ToggleReady(session, true);

            return;
        }

        if (ticker.RunLevel != GameRunLevel.InRound || ticker.UserHasJoinedGame(session))
            return;

        var station = action.Station;
        var jobId = action.JobId;
        if (jobId != null && station != EntityUid.Invalid)
        {
            if (!_prototypeManager.TryIndex<JobPrototype>(jobId, out var jobPrototype))
                return;

            if (_entityManager.TrySystem<StationJobsSystem>(out var stationJobs) &&
                (!stationJobs.TryGetJobSlot(station, jobPrototype, out var slots) || slots == 0))
            {
                _chatManager.DispatchServerMessage(session, $"{jobPrototype.LocalizedName} has no available slots.");
                return;
            }
        }

        ticker.MakeJoinGame(session, station, jobId);
    }

    private static void RegenerateChallenge(ActiveCaptcha active)
    {
        active.ChallengeId = Guid.NewGuid();
        active.Captcha = STCaptchaImageGenerator.Generate();
        active.CreatedAt = DateTime.UtcNow;
    }

    private void SendChallenge(INetChannel channel, ActiveCaptcha active, bool isRetry)
    {
        var msg = new MsgSTCaptchaChallenge
        {
            ChallengeId = active.ChallengeId,
            FrameWidth = active.Captcha.Width,
            FrameHeight = active.Captcha.Height,
            FrameCount = active.Captcha.FrameCount,
            Fps = active.Captcha.Fps,
            FramesBitPacked = active.Captcha.FramesBitPacked,
            AttemptsLeft = active.AttemptsLeft,
            IsRetry = isRetry,
        };
        _netManager.ServerSendMessage(msg, channel);
    }

    private sealed class ActiveCaptcha
    {
        public Guid ChallengeId;
        public GeneratedCaptcha Captcha;
        public int AttemptsLeft;
        public int RefreshesLeft;
        public DateTime CreatedAt;
        public DateTime LastRefreshAt;
        public PendingJoinAction PendingAction;
    }

    private readonly record struct PendingJoinAction(bool IsReady, EntityUid Station, string? JobId)
    {
        public static PendingJoinAction ForReady() => new(true, EntityUid.Invalid, null);
        public static PendingJoinAction ForLateJoin(EntityUid station, string? jobId) => new(false, station, jobId);
    }
}
