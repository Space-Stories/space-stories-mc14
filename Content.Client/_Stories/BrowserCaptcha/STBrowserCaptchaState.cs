using System.Threading;
using Robust.Client.State;
using Robust.Client.UserInterface;
using Timer = Robust.Shared.Timing.Timer;

namespace Content.Client._Stories.BrowserCaptcha;

public sealed class STBrowserCaptchaState : State
{
    [Dependency] private readonly STBrowserCaptchaManager _captchaManager = default!;
    [Dependency] private readonly IUserInterfaceManager _userInterfaceManager = default!;

    private STBrowserCaptchaGui? _gui;
    private readonly CancellationTokenSource _checkTimerCancel = new();

    protected override void Startup()
    {
        _gui = new STBrowserCaptchaGui();
        _userInterfaceManager.StateRoot.AddChild(_gui);

        Timer.SpawnRepeating(TimeSpan.FromSeconds(3), () =>
        {
            if (!string.IsNullOrEmpty(_captchaManager.CurrentUrl))
                _captchaManager.SendCheck();
        }, _checkTimerCancel.Token);
    }

    protected override void Shutdown()
    {
        _checkTimerCancel.Cancel();
        _gui?.Dispose();
        _gui = null;
    }
}
