using Robust.Shared.Timing;
using System.Globalization;
using System.IO;
using Content.Client._Stories.Chat;
using Content.Shared._RMC14.Marines;
using Content.Shared._RMC14.Xenonids;
using Content.Shared._Stories.SCCVars;
using Content.Shared._Stories.TTS;
using Robust.Client.Audio;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Utility;

namespace Content.Client._Stories.TTS;

public sealed class TTSSystem : EntitySystem
{
    [Dependency] private readonly IConfigurationManager _cfg = default!;
    [Dependency] private readonly IAudioManager _audioManager = default!;
    [Dependency] private readonly AudioSystem _audio = default!;
    [Dependency] private readonly ChatFilterSystem _chatFilter = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    private TimeSpan _lastPreviewRequest;
    private static readonly TimeSpan PreviewCooldown = TimeSpan.FromSeconds(1.0);

    private const float WhisperFade = 4f;
    public const int VoiceRange = 10;
    public const int WhisperClearRange = 2;
    public const int WhisperMuffledRange = 5;

    private const float MinimalVolume = -10f;
    private const float TtsMultiplier = 6f;

    private int _fileIdx = 0;
    private readonly HashSet<NetEntity> _mutedPlayers = new();

    public override void Initialize()
    {
        SubscribeNetworkEvent<PlayTTSEvent>(OnPlayTTS);
    }

    public void RequestPreviewTTS(string voiceId, bool isHunter = false)
    {
        var curTime = _timing.CurTime;
        if (curTime < _lastPreviewRequest + PreviewCooldown)
            return;

        _lastPreviewRequest = curTime;
        RaiseNetworkEvent(new RequestPreviewTTSEvent(voiceId, isHunter));
    }

    public void Mute(NetEntity netEntity)
    {
        _mutedPlayers.Add(netEntity);
    }

    public void Unmute(NetEntity netEntity)
    {
        _mutedPlayers.Remove(netEntity);
    }

    public bool IsMuted(NetEntity netEntity)
    {
        return _mutedPlayers.Contains(netEntity);
    }

    private void OnPlayTTS(PlayTTSEvent ev)
    {
        if (!_cfg.GetCVar(SCCVars.TTSEnabledClient))
            return;

        if (_chatFilter.IsLocalBanwordPresent(ev.Text))
        {
            return;
        }

        if (ev.OriginalSourceUid.HasValue && IsMuted(ev.OriginalSourceUid.Value))
            return;

        if (ev.Data.Length == 0)
        {
            return;
        }

        var name = "Unknown";
        if (ev.OriginalSourceUid.HasValue && TryGetEntity(ev.OriginalSourceUid.Value, out var sourceEnt))
        {
            name = MetaData(sourceEnt.Value).EntityName;
        }

        var filePath = new ResPath($"{_fileIdx++}.ogg");
        using var stream = new MemoryStream(ev.Data);
        var audioStream = _audioManager.LoadAudioOggVorbis(stream, filePath.ToString());

        float volumeCVar = _cfg.GetCVar(SCCVars.TTSVolumeOther);

        if (ev.IsAnnounce)
        {
            volumeCVar = _cfg.GetCVar(SCCVars.TTSVolumeAnnounce);
        }
        else if (ev.IsRadio)
        {
            volumeCVar = _cfg.GetCVar(SCCVars.TTSVolumeRadio);

            if (ev.RadioChannel != null)
            {
                var str = _cfg.GetCVar(SCCVars.TTSRadioVolumes);
                if (!string.IsNullOrWhiteSpace(str))
                {
                    var pairs = str.Split(';');
                    foreach (var pair in pairs)
                    {
                        var kv = pair.Split('=');
                        if (kv.Length == 2 && kv[0] == ev.RadioChannel && float.TryParse(kv[1], CultureInfo.InvariantCulture, out var vol))
                        {
                            volumeCVar = vol;
                            break;
                        }
                    }
                }
            }
        }
        else if (ev.SourceUid != null && TryGetEntity(ev.SourceUid.Value, out var source) && source.HasValue)
        {
            if (HasComp<MarineComponent>(source.Value))
                volumeCVar = _cfg.GetCVar(SCCVars.TTSVolumeMarines);
            else if (HasComp<XenoComponent>(source.Value))
                volumeCVar = _cfg.GetCVar(SCCVars.TTSVolumeXenos);
        }

        var audioParams = AudioParams.Default
            .WithVolume(AdjustVolume(ev.IsWhisper, volumeCVar, ev.VolumeMultiplier))
            .WithMaxDistance(AdjustDistance(ev.IsWhisper, ev.MaxDistanceOverride));

        if (ev.ReferenceDistanceOverride != null)
            audioParams = audioParams.WithReferenceDistance(ev.ReferenceDistanceOverride.Value);

        if (ev.RolloffFactorOverride != null)
            audioParams = audioParams.WithRolloffFactor(ev.RolloffFactorOverride.Value);

        if (ev.SourceUid != null && TryGetEntity(ev.SourceUid.Value, out var sourceUid))
        {
            _audio.PlayEntity(audioStream, sourceUid.Value, new ResolvedPathSpecifier(filePath), audioParams);
        }
        else
        {
            _audio.PlayGlobal(audioStream, new ResolvedPathSpecifier(filePath), audioParams);
        }
    }

    private float AdjustVolume(bool isWhisper, float volumeCVar, float volumeMultiplier)
    {
        var masterVolumeCVar = _cfg.GetCVar(SCCVars.TTSVolumeMaster);
        var combinedMultiplier = volumeCVar * masterVolumeCVar * TtsMultiplier * volumeMultiplier;

        var volume = MinimalVolume + SharedAudioSystem.GainToVolume(combinedMultiplier);

        if (isWhisper)
        {
            volume -= SharedAudioSystem.GainToVolume(WhisperFade);
        }

        return volume;
    }

    private float AdjustDistance(bool isWhisper, float? maxDistanceOverride)
    {
        return maxDistanceOverride ?? (isWhisper ? WhisperMuffledRange : VoiceRange);
    }
}
