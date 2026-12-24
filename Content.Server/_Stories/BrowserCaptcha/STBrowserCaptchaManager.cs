using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Content.Server._Stories.DiscordAuth;
using Content.Server.Database;
using Content.Shared._Stories.BrowserCaptcha;
using Content.Shared._Stories.SCCVars;
using Content.Shared.Players.PlayTimeTracking;
using JetBrains.Annotations;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Server._Stories.BrowserCaptcha;

public sealed class STBrowserCaptchaManager
{
    [Dependency] private readonly IConfigurationManager _cfg = default!;
    [Dependency] private readonly IServerDbManager _db = default!;
    [Dependency] private readonly DiscordAuthManager _discordAuth = default!;
    [Dependency] private readonly ILogManager _logManager = default!;
    [Dependency] private readonly IServerNetManager _netMgr = default!;
    [Dependency] private readonly IPlayerManager _playerMgr = default!;

    private ISawmill _sawmill = default!;
    private readonly HttpClient _httpClient = new() { Timeout = TimeSpan.FromSeconds(10) };
    private readonly HashSet<NetUserId> _verifiedPlayers = new();
    private readonly Dictionary<NetUserId, PendingCaptchaState> _pending = new();

    private bool _enabled;
    private string _apiUrl = string.Empty;
    private string _apiKey = string.Empty;
    private int _exemptPlaytimeMinutes = 120;
    private bool _cloudflareEnabled = true;
    private bool _yandexEnabled = true;
    private bool _failOpen = true;

    public event EventHandler<ICommonSession>? PlayerVerified;

    public void Initialize()
    {
        _sawmill = _logManager.GetSawmill("browser_captcha");

        _cfg.OnValueChanged(SCCVars.BrowserCaptchaEnabled, v => _enabled = v, true);
        _cfg.OnValueChanged(SCCVars.BrowserCaptchaApiUrl, v => _apiUrl = v, true);
        _cfg.OnValueChanged(SCCVars.BrowserCaptchaApiKey, v => _apiKey = v, true);
        _cfg.OnValueChanged(SCCVars.BrowserCaptchaExemptPlaytimeMinutes, v => _exemptPlaytimeMinutes = v, true);
        _cfg.OnValueChanged(SCCVars.BrowserCaptchaCloudflareEnabled, v => _cloudflareEnabled = v, true);
        _cfg.OnValueChanged(SCCVars.BrowserCaptchaYandexEnabled, v => _yandexEnabled = v, true);
        _cfg.OnValueChanged(SCCVars.BrowserCaptchaFailOpen, v => _failOpen = v, true);

        _netMgr.RegisterNetMessage<MsgSTBrowserCaptchaRequired>();
        _netMgr.RegisterNetMessage<MsgSTBrowserCaptchaSelect>(OnSelect);
        _netMgr.RegisterNetMessage<MsgSTBrowserCaptchaUrl>();
        _netMgr.RegisterNetMessage<MsgSTBrowserCaptchaCheck>(OnCheck);

        _discordAuth.PlayerVerified += OnDiscordVerified;
        _netMgr.Disconnect += OnDisconnected;
    }

    private void OnDisconnected(object? sender, NetDisconnectedArgs e)
    {
        _pending.Remove(e.Channel.UserId);
    }

    private async void OnDiscordVerified(object? sender, ICommonSession session)
    {
        if (!_enabled || _verifiedPlayers.Contains(session.UserId))
        {
            PlayerVerified?.Invoke(this, session);
            return;
        }

        try
        {
            if (await _db.GetAdminDataForAsync(session.UserId) != null)
            {
                _verifiedPlayers.Add(session.UserId);
                PlayerVerified?.Invoke(this, session);
                return;
            }

            if (_exemptPlaytimeMinutes > 0)
            {
                var playtimes = await _db.GetPlayTimes(session.UserId);
                var overall = playtimes.Find(p => p.Tracker == PlayTimeTrackingShared.TrackerOverall);
                if (overall != null && overall.TimeSpent >= TimeSpan.FromMinutes(_exemptPlaytimeMinutes))
                {
                    _verifiedPlayers.Add(session.UserId);
                    PlayerVerified?.Invoke(this, session);
                    return;
                }
            }
        }
        catch (Exception e)
        {
            _sawmill.Error($"Failed checking captcha exemption for {session.UserId}: {e}");
            HandleApiFailure(session);
            return;
        }

        if (!IsSessionConnected(session))
            return;

        var providers = GetEnabledProviders();
        if (providers.Count == 0 || string.IsNullOrWhiteSpace(_apiUrl))
        {
            _sawmill.Error("Browser captcha is enabled, but API URL or providers are not configured.");
            HandleApiFailure(session);
            return;
        }

        var ip = GetNormalizedIp(session.Channel.RemoteEndPoint.Address);

        bool alreadyVerified;
        try
        {
            alreadyVerified = await IsVerifiedAsync(session.UserId, ip);
        }
        catch (Exception e)
        {
            _sawmill.Error($"Browser captcha status check failed for {session.UserId}: {e}");
            HandleApiFailure(session);
            return;
        }

        if (!IsSessionConnected(session))
            return;

        if (alreadyVerified)
        {
            _verifiedPlayers.Add(session.UserId);
            PlayerVerified?.Invoke(this, session);
            return;
        }

        _pending[session.UserId] = new PendingCaptchaState(ip);
        _netMgr.ServerSendMessage(new MsgSTBrowserCaptchaRequired { Providers = providers }, session.Channel);
    }

    private async void OnSelect(MsgSTBrowserCaptchaSelect msg)
    {
        var userId = msg.MsgChannel.UserId;
        if (!_pending.TryGetValue(userId, out var state))
            return;

        if (!IsProviderEnabled(msg.Provider))
            return;

        var now = DateTime.UtcNow;
        if ((now - state.LastSelectAt).TotalSeconds < 5.0)
            return;

        if (state.CachedProvider == msg.Provider &&
            !string.IsNullOrEmpty(state.CachedUrl) &&
            (now - state.CachedAt).TotalMinutes < 9.0)
        {
            state.LastSelectAt = now;
            _netMgr.ServerSendMessage(new MsgSTBrowserCaptchaUrl
            {
                Provider = msg.Provider,
                Url = state.CachedUrl,
            }, msg.MsgChannel);
            return;
        }

        if (state.SelectCount >= 4)
        {
            _netMgr.ServerSendMessage(new MsgSTBrowserCaptchaUrl
            {
                Provider = msg.Provider,
                Error = Loc.GetString("stories-browser-captcha-error"),
            }, msg.MsgChannel);
            return;
        }

        state.LastSelectAt = now;
        state.SelectCount++;

        try
        {
            var url = await CreateSessionUrlAsync(userId, state.Ip, msg.Provider);
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            {
                _sawmill.Error($"Browser captcha API returned invalid URL for {userId}: {url}");
                _netMgr.ServerSendMessage(new MsgSTBrowserCaptchaUrl
                {
                    Provider = msg.Provider,
                    Error = Loc.GetString("stories-browser-captcha-error"),
                }, msg.MsgChannel);
                return;
            }

            if (!msg.MsgChannel.IsConnected)
                return;

            state.CachedProvider = msg.Provider;
            state.CachedUrl = url;
            state.CachedAt = DateTime.UtcNow;

            _netMgr.ServerSendMessage(new MsgSTBrowserCaptchaUrl
            {
                Provider = msg.Provider,
                Url = url,
            }, msg.MsgChannel);
        }
        catch (Exception e)
        {
            _sawmill.Error($"Browser captcha session creation failed for {userId}: {e}");
            if (msg.MsgChannel.IsConnected)
            {
                _netMgr.ServerSendMessage(new MsgSTBrowserCaptchaUrl
                {
                    Provider = msg.Provider,
                    Error = Loc.GetString("stories-browser-captcha-error"),
                }, msg.MsgChannel);
            }
        }
    }

    private async void OnCheck(MsgSTBrowserCaptchaCheck msg)
    {
        var userId = msg.MsgChannel.UserId;
        if (!_pending.TryGetValue(userId, out var state))
            return;

        if (state.Checking)
            return;

        var now = DateTime.UtcNow;
        if ((now - state.LastCheckAt).TotalSeconds < 2.0)
            return;

        state.LastCheckAt = now;
        state.Checking = true;

        try
        {
            var isVerified = await IsVerifiedAsync(userId, state.Ip);
            if (!isVerified)
                return;

            if (!_playerMgr.TryGetSessionById(userId, out var session) || !IsSessionConnected(session))
                return;

            _pending.Remove(userId);
            _verifiedPlayers.Add(userId);
            PlayerVerified?.Invoke(this, session);
        }
        catch (Exception e)
        {
            _sawmill.Error($"Browser captcha check failed for {userId}: {e}");
        }
        finally
        {
            state.Checking = false;
        }
    }

    private async Task<bool> IsVerifiedAsync(NetUserId userId, string ip, CancellationToken cancel = default)
    {
        var requestUrl = $"{_apiUrl.TrimEnd('/')}/status/{WebUtility.UrlEncode(userId.ToString())}?ip={WebUtility.UrlEncode(ip)}";
        using var request = new HttpRequestMessage(HttpMethod.Get, requestUrl);
        AddApiKey(request);

        using var response = await _httpClient.SendAsync(request, cancel);
        if (!response.IsSuccessStatusCode)
        {
            var content = await response.Content.ReadAsStringAsync(cancel);
            throw new HttpRequestException($"Captcha status API returned {response.StatusCode}: {content}");
        }

        var data = await response.Content.ReadFromJsonAsync<CaptchaStatusResponse>(cancellationToken: cancel);
        return data?.Verified == true;
    }

    private async Task<string> CreateSessionUrlAsync(
        NetUserId userId,
        string ip,
        STCaptchaProvider provider,
        CancellationToken cancel = default)
    {
        var requestUrl = $"{_apiUrl.TrimEnd('/')}/session";
        var payload = JsonSerializer.Serialize(new CaptchaSessionRequest(
            userId.ToString(),
            ip,
            provider.ToString().ToLowerInvariant()));
        using var request = new HttpRequestMessage(HttpMethod.Post, requestUrl)
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json"),
        };
        AddApiKey(request);

        using var response = await _httpClient.SendAsync(request, cancel);
        if (!response.IsSuccessStatusCode)
        {
            var content = await response.Content.ReadAsStringAsync(cancel);
            throw new HttpRequestException($"Captcha session API returned {response.StatusCode}: {content}");
        }

        var data = await response.Content.ReadFromJsonAsync<CaptchaSessionResponse>(cancellationToken: cancel);
        return data?.Url ?? string.Empty;
    }

    private void AddApiKey(HttpRequestMessage request)
    {
        if (!string.IsNullOrEmpty(_apiKey))
            request.Headers.TryAddWithoutValidation("X-Api-Key", _apiKey);
    }

    private void HandleApiFailure(ICommonSession session)
    {
        if (!IsSessionConnected(session))
            return;

        if (_failOpen)
        {
            PlayerVerified?.Invoke(this, session);
            return;
        }

        session.Channel.Disconnect(Loc.GetString("stories-browser-captcha-unavailable"));
    }

    private List<STCaptchaProvider> GetEnabledProviders()
    {
        var list = new List<STCaptchaProvider>(2);
        if (_cloudflareEnabled)
            list.Add(STCaptchaProvider.Cloudflare);
        if (_yandexEnabled)
            list.Add(STCaptchaProvider.Yandex);

        return list;
    }

    private bool IsProviderEnabled(STCaptchaProvider provider)
    {
        return provider switch
        {
            STCaptchaProvider.Cloudflare => _cloudflareEnabled,
            STCaptchaProvider.Yandex => _yandexEnabled,
            _ => false,
        };
    }

    private static string GetNormalizedIp(IPAddress address)
    {
        return address.IsIPv4MappedToIPv6 ? address.MapToIPv4().ToString() : address.ToString();
    }

    private static bool IsSessionConnected(ICommonSession session)
    {
        return session.Status != SessionStatus.Disconnected && session.Channel.IsConnected;
    }

    private sealed class PendingCaptchaState(string ip)
    {
        public readonly string Ip = ip;
        public DateTime LastSelectAt = DateTime.MinValue;
        public DateTime LastCheckAt = DateTime.MinValue;
        public bool Checking;
        public int SelectCount;
        public STCaptchaProvider? CachedProvider;
        public string CachedUrl = string.Empty;
        public DateTime CachedAt = DateTime.MinValue;
    }

    [UsedImplicitly]
    private sealed record CaptchaSessionRequest(
        [property: JsonPropertyName("userId")] string UserId,
        [property: JsonPropertyName("ip")] string Ip,
        [property: JsonPropertyName("provider")] string Provider);

    [UsedImplicitly]
    private sealed record CaptchaSessionResponse(
        [property: JsonPropertyName("url")] string Url);

    [UsedImplicitly]
    private sealed record CaptchaStatusResponse(
        [property: JsonPropertyName("verified")] bool Verified);
}
