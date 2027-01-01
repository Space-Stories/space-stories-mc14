using Content.Shared._Stories.BrowserCaptcha;
using Robust.Client.State;
using Robust.Client.UserInterface;
using Robust.Shared.Network;

namespace Content.Client._Stories.BrowserCaptcha;

public sealed class STBrowserCaptchaManager
{
    [Dependency] private readonly IClientNetManager _netManager = default!;
    [Dependency] private readonly IStateManager _stateManager = default!;

    private readonly List<STCaptchaProvider> _availableProviders = new();

    public IReadOnlyList<STCaptchaProvider> AvailableProviders => _availableProviders;
    public string CurrentUrl { get; private set; } = string.Empty;
    public STCaptchaProvider? SelectedProvider { get; private set; }
    public string ErrorMessage { get; private set; } = string.Empty;

    public event Action? StateUpdated;

    public void Initialize()
    {
        _netManager.RegisterNetMessage<MsgSTBrowserCaptchaRequired>(OnRequired);
        _netManager.RegisterNetMessage<MsgSTBrowserCaptchaSelect>();
        _netManager.RegisterNetMessage<MsgSTBrowserCaptchaUrl>(OnUrl);
        _netManager.RegisterNetMessage<MsgSTBrowserCaptchaCheck>();
    }

    public void SelectProvider(STCaptchaProvider provider)
    {
        SelectedProvider = provider;
        ErrorMessage = string.Empty;
        CurrentUrl = string.Empty;
        StateUpdated?.Invoke();

        _netManager.ClientSendMessage(new MsgSTBrowserCaptchaSelect { Provider = provider });
    }

    public void ResetSelection()
    {
        SelectedProvider = null;
        CurrentUrl = string.Empty;
        ErrorMessage = string.Empty;
        StateUpdated?.Invoke();
    }

    public void SendCheck()
    {
        _netManager.ClientSendMessage(new MsgSTBrowserCaptchaCheck());
    }

    private void OnRequired(MsgSTBrowserCaptchaRequired msg)
    {
        _availableProviders.Clear();
        _availableProviders.AddRange(msg.Providers);
        CurrentUrl = string.Empty;
        SelectedProvider = null;
        ErrorMessage = string.Empty;

        if (_stateManager.CurrentState is not STBrowserCaptchaState)
            _stateManager.RequestStateChange<STBrowserCaptchaState>();
        else
            StateUpdated?.Invoke();
    }

    private void OnUrl(MsgSTBrowserCaptchaUrl msg)
    {
        if (!string.IsNullOrEmpty(msg.Error))
        {
            ErrorMessage = msg.Error;
            CurrentUrl = string.Empty;
            StateUpdated?.Invoke();
            return;
        }

        if (!msg.Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
            !msg.Url.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            ErrorMessage = Loc.GetString("stories-browser-captcha-error");
            CurrentUrl = string.Empty;
            StateUpdated?.Invoke();
            return;
        }

        SelectedProvider = msg.Provider;
        CurrentUrl = msg.Url;
        ErrorMessage = string.Empty;
        StateUpdated?.Invoke();

        IoCManager.Resolve<IUriOpener>().OpenUri(msg.Url);
    }
}
