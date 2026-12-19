using System.Net;
using Content.Server.Administration.Managers;
using Content.Server.Chat.Managers;
using Content.Server.Database;
using Content.Shared._Stories.SCCVars;
using Content.Shared.CCVar;
using Content.Shared.Info;
using Robust.Shared.Configuration;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Server.Info;

public sealed partial class RulesManager
{
    [Dependency] private IServerDbManager _dbManager = default!;
    [Dependency] private INetManager _netManager = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    // Stories-AntiBot-Start
    [Dependency] private IAdminManager _adminManager = default!;
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private ILogManager _logManager = default!;

    private ISawmill _sawmill = default!;
    private readonly Dictionary<NetUserId, DateTime> _pendingRules = new();
    // Stories-AntiBot-End

    private static DateTime LastValidReadTime => DateTime.UtcNow - TimeSpan.FromDays(60);

    public void Initialize()
    {
        // Stories-AntiBot-Start
        _sawmill = _logManager.GetSawmill("rules");
        _netManager.Disconnect += OnDisconnected;
        // Stories-AntiBot-End
        _netManager.Connected += OnConnected;
        _netManager.RegisterNetMessage<SendRulesInformationMessage>();
        _netManager.RegisterNetMessage<RulesAcceptedMessage>(OnRulesAccepted);
    }

    // Stories-AntiBot-Start
    private void OnDisconnected(object? sender, NetDisconnectedArgs e)
    {
        _pendingRules.Remove(e.Channel.UserId);
    }
    // Stories-AntiBot-End

    private async void OnConnected(object? sender, NetChannelArgs e)
    {
        var isLocalhost = IPAddress.IsLoopback(e.Channel.RemoteEndPoint.Address) &&
                              _cfg.GetCVar(CCVars.RulesExemptLocal);

        // Stories-AntiBot-Start
        if (!isLocalhost)
            _pendingRules[e.Channel.UserId] = DateTime.UtcNow;
        // Stories-AntiBot-End

        var lastRead = await _dbManager.GetLastReadRules(e.Channel.UserId);

        // Stories-AntiBot-Start
        if (!e.Channel.IsConnected)
        {
            _pendingRules.Remove(e.Channel.UserId);
            return;
        }
        // Stories-AntiBot-End

        var hasCooldown = lastRead > LastValidReadTime;

        // Stories-AntiBot-Start
        if (isLocalhost || hasCooldown)
            _pendingRules.Remove(e.Channel.UserId);
        else
            _pendingRules[e.Channel.UserId] = DateTime.UtcNow;
        // Stories-AntiBot-End

        var showRulesMessage = new SendRulesInformationMessage
        {
            PopupTime = _cfg.GetCVar(CCVars.RulesWaitTime),
            CoreRules = _cfg.GetCVar(CCVars.RulesFile),
            ShouldShowRules = !isLocalhost && !hasCooldown,
        };
        _netManager.ServerSendMessage(showRulesMessage, e.Channel);
    }

    private async void OnRulesAccepted(RulesAcceptedMessage message)
    {
        // Stories-AntiBot-Start
        if (_pendingRules.TryGetValue(message.MsgChannel.UserId, out var sentAt))
        {
            var minWait = MathF.Max(0f, _cfg.GetCVar(CCVars.RulesWaitTime) - 1.5f);
            if ((DateTime.UtcNow - sentAt).TotalSeconds < minWait)
            {
                _sawmill.Warning($"Player {message.MsgChannel.UserName} ({message.MsgChannel.UserId}) sent RulesAcceptedMessage too early ({(DateTime.UtcNow - sentAt).TotalSeconds:F2}s < {minWait:F2}s).");
                return;
            }

            _pendingRules.Remove(message.MsgChannel.UserId);
        }
        // Stories-AntiBot-End

        var date = DateTime.UtcNow;
        await _dbManager.SetLastReadRules(message.MsgChannel.UserId, date);
    }

    // Stories-AntiBot-Start
    public bool TryKickUnacceptedRules(ICommonSession player)
    {
        if (!_cfg.GetCVar(SCCVars.AntibotKickUnacceptedRules) ||
            !_pendingRules.ContainsKey(player.UserId) ||
            _adminManager.IsAdmin(player))
        {
            return false;
        }

        _sawmill.Warning($"Kicking {player.Name} ({player.UserId}) for attempting to join round before accepting rules.");
        _chatManager.SendAdminAlert(Loc.GetString("stories-antibot-rules-kick-alert", ("player", player.Name)));
        player.Channel.Disconnect(Loc.GetString("stories-antibot-rules-not-accepted-kick"));
        return true;
    }
    // Stories-AntiBot-End
}
