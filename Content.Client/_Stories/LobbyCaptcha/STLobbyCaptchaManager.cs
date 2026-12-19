using System.Numerics;
using Content.Shared._Stories.LobbyCaptcha;
using Robust.Client.Graphics;
using Robust.Shared.Network;
using Robust.Shared.Random;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Client._Stories.LobbyCaptcha;

public sealed class STLobbyCaptchaManager
{
    [Dependency] private readonly IClyde _clyde = default!;
    [Dependency] private readonly IClientNetManager _netManager = default!;
    [Dependency] private readonly IRobustRandom _random = default!;

    private static readonly Rgba32 PixelLight = new(218, 232, 224, 255);
    private static readonly Rgba32 PixelDark = new(18, 24, 32, 255);

    private STCaptchaWindow? _window;
    private Guid _currentChallengeId;

    public void Initialize()
    {
        _netManager.RegisterNetMessage<MsgSTCaptchaChallenge>(OnCaptchaChallenge);
        _netManager.RegisterNetMessage<MsgSTCaptchaResponse>();
        _netManager.RegisterNetMessage<MsgSTCaptchaRefresh>();
        _netManager.RegisterNetMessage<MsgSTCaptchaResult>(OnCaptchaResult);
        _netManager.Disconnect += OnDisconnected;
    }

    private void OnDisconnected(object? sender, NetDisconnectedArgs e)
    {
        CloseWindow();
    }

    private void OnCaptchaChallenge(MsgSTCaptchaChallenge msg)
    {
        _currentChallengeId = msg.ChallengeId;

        var frames = DecodeFrames(msg);

        if (_window == null || _window.Disposed)
        {
            _window = new STCaptchaWindow();
            _window.OnSubmit += OnSubmit;
            _window.OnRefresh += OnRefresh;
            _window.OnClose += () => _window = null;
        }

        _window.UpdateChallenge(frames, msg.Fps, msg.AttemptsLeft, msg.IsRetry);

        var relPos = new Vector2(_random.NextFloat(0.18f, 0.82f), _random.NextFloat(0.20f, 0.80f));
        _window.OpenCenteredAt(relPos);
    }

    private OwnedTexture[] DecodeFrames(MsgSTCaptchaChallenge msg)
    {
        var width = (int) msg.FrameWidth;
        var height = (int) msg.FrameHeight;
        var frameCount = (int) msg.FrameCount;
        var packed = msg.FramesBitPacked;
        var frames = new OwnedTexture[frameCount];

        var bitIndex = 0;
        for (var f = 0; f < frameCount; f++)
        {
            using var image = new Image<Rgba32>(width, height);
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var isLight = (packed[bitIndex >> 3] & (1 << (bitIndex & 7))) != 0;
                    image[x, y] = isLight ? PixelLight : PixelDark;
                    bitIndex++;
                }
            }

            frames[f] = _clyde.LoadTextureFromImage(image, "STCaptcha");
        }

        return frames;
    }

    private void OnCaptchaResult(MsgSTCaptchaResult msg)
    {
        if (msg.Success)
            CloseWindow();
    }

    private void OnSubmit(string answer)
    {
        _netManager.ClientSendMessage(new MsgSTCaptchaResponse
        {
            ChallengeId = _currentChallengeId,
            Answer = answer,
        });
    }

    private void OnRefresh()
    {
        _netManager.ClientSendMessage(new MsgSTCaptchaRefresh
        {
            ChallengeId = _currentChallengeId,
        });
    }

    private void CloseWindow()
    {
        if (_window != null && !_window.Disposed)
            _window.Close();

        _window = null;
    }
}
