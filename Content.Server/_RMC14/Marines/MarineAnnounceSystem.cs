using Content.Server._RMC14.Rules.DistressSignal;
using Content.Server._Stories.TTS;
using Content.Server.Administration.Logs;
using Content.Server.Chat.Managers;
using Content.Server.Radio.EntitySystems;
using Content.Shared._RMC14.AlertLevel;
using Content.Shared._RMC14.Announce;
using Content.Shared._RMC14.ARES;
using Content.Shared._RMC14.ARES.Logs;
using Content.Shared._RMC14.Dropship;
using Content.Shared._RMC14.Marines.Announce;
using Content.Shared._RMC14.Marines.GroundsideOperations;
using Content.Shared._RMC14.Marines.Squads;
using Content.Shared._RMC14.Rules;
using Content.Shared._Stories.SCCVars;
using Content.Shared._Stories.TTS;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.Radio;
using Robust.Server.Audio;
using Robust.Shared.Audio;
using Robust.Shared.Configuration;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._RMC14.Marines;

public sealed partial class MarineAnnounceSystem : SharedMarineAnnounceSystem
{
    [Dependency] private IAdminLogManager _adminLogs = default!;
    [Dependency] private RMCAlertLevelSystem _alertLevel = default!;
    [Dependency] private RMCAnnouncementOverlaySystem _announcementOverlay = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private IConfigurationManager _configManager = default!; // Stories-TTS
    [Dependency] private ARESCoreSystem _core = default!;
    [Dependency] private CMDistressSignalRuleSystem _distressSignal = default!;
    [Dependency] private SharedDropshipSystem _dropship = default!;
    [Dependency] private RadioSystem _radio = default!;
    [Dependency] private SquadSystem _squad = default!;
    [Dependency] private TTSSystem _tts = default!; // Stories-TTS

    private static readonly EntProtoId<ARESLogTypeComponent> LogCat = "ARESTabAnnouncementLogs";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MarineCommunicationsComputerComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<MarineCommunicationsComputerComponent, BoundUIOpenedEvent>(OnBUIOpened);

        SubscribeLocalEvent<RMCAlertLevelChangedEvent>(OnAlertLevelChanged);
        SubscribeLocalEvent<RMCPlanetComponent, RMCPlanetAddedEvent>(OnPlanetAdded);

        Subs.BuiEvents<MarineCommunicationsComputerComponent>(MarineCommunicationsComputerUI.Key,
            subs =>
            {
                subs.Event<MarineCommunicationsDesignatePrimaryLZMsg>(OnMarineCommunicationsDesignatePrimaryLZMsg);
            });
        Subs.BuiEvents<GroundsideOperationsConsoleComponent>(GroundsideOperationsConsoleUi.Key,
            subs =>
            {
                subs.Event<MarineCommunicationsDesignatePrimaryLZMsg>(OnGroundsideOperationsDesignatePrimaryLZMsg);
            });
    }

    private void OnMapInit(Entity<MarineCommunicationsComputerComponent> computer, ref MapInitEvent args)
    {
        UpdatePlanetMap(computer);
    }

    private void OnBUIOpened(Entity<MarineCommunicationsComputerComponent> computer, ref BoundUIOpenedEvent args)
    {
        UpdatePlanetMap(computer);
    }

    private void OnPlanetAdded(Entity<RMCPlanetComponent> ent, ref RMCPlanetAddedEvent args)
    {
        UpdateCommunicationsComputers();
    }

    private void OnAlertLevelChanged(ref RMCAlertLevelChangedEvent ev)
    {
        UpdateCommunicationsComputers();
    }

    private void UpdateCommunicationsComputers()
    {
        var computers = EntityQueryEnumerator<MarineCommunicationsComputerComponent>();
        while (computers.MoveNext(out var uid, out var computer))
        {
            UpdatePlanetMap((uid, computer));
        }
    }

    private void OnMarineCommunicationsDesignatePrimaryLZMsg(
        Entity<MarineCommunicationsComputerComponent> computer,
        ref MarineCommunicationsDesignatePrimaryLZMsg args)
    {
        var user = args.Actor;
        if (!computer.Comp.CanDesignateLZ)
            return;

        if (!TryGetEntity(args.LZ, out var lz))
        {
            Log.Warning($"{ToPrettyString(user)} tried to designate invalid entity {args.LZ} as primary LZ!");
            return;
        }

        if (!_dropship.TryDesignatePrimaryLZ(user, lz.Value))
            return;

        _core.CreateARESLog(computer, LogCat, (string)$"{Name(args.Actor)} designated Primary LZ as: {Name(lz.Value)}");
    }

    private void OnGroundsideOperationsDesignatePrimaryLZMsg(
        Entity<GroundsideOperationsConsoleComponent> ent,
        ref MarineCommunicationsDesignatePrimaryLZMsg args)
    {
        if (TryComp(ent, out MarineCommunicationsComputerComponent? communications))
            OnMarineCommunicationsDesignatePrimaryLZMsg((ent.Owner, communications), ref args);
    }

    private void UpdatePlanetMap(Entity<MarineCommunicationsComputerComponent> computer)
    {
        computer.Comp.Planet = _distressSignal.SelectedPlanetMapName ?? string.Empty;
        computer.Comp.Operation = _distressSignal.OperationName ?? string.Empty;
        computer.Comp.LandingZones.Clear();

        if (computer.Comp.CanDesignateLZ)
        {
            foreach (var (id, metaData) in _dropship.GetPrimaryLZCandidates())
            {
                computer.Comp.LandingZones.Add(new LandingZone(GetNetEntity(id), metaData.EntityName));
            }
        }

        computer.Comp.LandingZones.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.Ordinal));
        computer.Comp.DistressBeaconEnabled = computer.Comp.CanTransmitDistress && _alertLevel.IsRedOrDeltaAlert();
        Dirty(computer);
    }

    public override void AnnounceToMarines(
        string message,
        SoundSpecifier? sound = null,
        Filter? filter = null,
        RMCAnnouncementOverlay? overlay = null)
    {
        // Stories-Chat-Start
        filter = filter == null ? GetAnnouncementFilter() : GetMarineFilter(filter);
        AnnounceToFilter(message, filter, sound ?? DefaultAnnouncementSound, overlay);
        // Stories-Chat-End
    }

    // Stories-TTS-Start
    protected override void DispatchSignedAnnouncement(
        EntityUid sender,
        string message,
        string wrappedMessage,
        string author,
        SoundSpecifier? sound,
        Filter? filter,
        RMCAnnouncementOverlay? overlay)
    {
        filter = filter == null ? GetAnnouncementFilter() : GetMarineFilter(filter);
        AnnounceToFilter(message, filter, sound ?? DefaultAnnouncementSound, overlay, wrappedMessage, sender);

        var voice = _configManager.GetCVar(SCCVars.TTSCommandVoice);
        if (TryComp<TTSComponent>(sender, out var tts) && !string.IsNullOrEmpty(tts.VoicePrototypeId))
            voice = tts.VoicePrototypeId;

        PlayCommandTTS(message, author, voice, filter);
    }

    public override void AnnounceHighCommand(
        string message,
        string? author = null,
        SoundSpecifier? sound = null,
        string? voiceId = null)
    {
        var filter = GetAnnouncementFilter();
        author ??= Loc.GetString("rmc-announcement-author-highcommand");
        AnnounceToFilter(message, filter, sound ?? DefaultAnnouncementSound, wrappedMessage: FormatHighCommand(author, message));
        PlayCommandTTS(message, author, voiceId ?? _configManager.GetCVar(SCCVars.TTSHighCommandVoice), filter);
    }

    private void PlayCommandTTS(string message, string author, string voice, Filter filter)
    {
        if (filter.Count == 0 || !_configManager.GetCVar(SCCVars.TTSEnabled))
            return;

        var aresVoice = _configManager.GetCVar(SCCVars.TTSAresVoice);
        var header = Loc.GetString("tts-announce-header", ("author", author));
        var cleanHeader = FormattedMessage.RemoveMarkupPermissive(header).Trim();
        if (!string.IsNullOrEmpty(aresVoice))
            _tts.PlayGlobalTTS(cleanHeader, aresVoice, filter, TTSAudioEffect.Ares, isAnnounce: true);

        if (string.IsNullOrEmpty(voice))
            return;

        var wordCount = cleanHeader.Split(new[] { ' ', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).Length;
        var delay = TimeSpan.FromSeconds(Math.Max(3.0, wordCount * 0.65));
        Timer.Spawn(delay, () => _tts.PlayGlobalTTS(message, voice, filter, isAnnounce: true));
    }
    // Stories-TTS-End

    public override void AnnounceRadio(
        EntityUid sender,
        string message,
        ProtoId<RadioChannelPrototype> channel)
    {
        AnnounceRadio(sender, message, channel, true);
    }

    public void AnnounceRadio(
        EntityUid sender,
        string message,
        ProtoId<RadioChannelPrototype> channel,
        bool playTTS)
    {
        base.AnnounceRadio(sender, message, channel);

        _adminLogs.Add(LogType.RMCMarineAnnounce, $"{ToPrettyString(sender):source} marine announced radio message: {message}");
        _radio.SendRadioMessage(sender, message, channel, sender);
    }

    public override void AnnounceARESStaging(
        EntityUid? source,
        string message,
        SoundSpecifier? sound = null,
        LocId? announcement = null,
        RMCAnnouncementOverlay? overlay = null)
    {
        AnnounceARESStaging(source, message, sound, announcement, true, overlay); // Stories-TTS
    }

    // Stories-TTS-Start
    public void AnnounceARESStaging(
        EntityUid? source,
        string message,
        SoundSpecifier? sound = null,
        LocId? announcement = null,
        bool playTTS = true,
        RMCAnnouncementOverlay? overlay = null)
    {
        base.AnnounceARESStaging(source, message, sound, announcement, overlay);

        var wrappedMessage = FormatARESStaging(announcement, message);

        var filter = GetAnnouncementFilter();
        AnnounceToFilter(message, filter, sound ?? DefaultAnnouncementSound, overlay, wrappedMessage);
        if (source != null)
            _adminLogs.Add(LogType.RMCMarineAnnounce, $"{ToPrettyString(source.Value):player} ARES announced message: {wrappedMessage}");

        var voice = _configManager.GetCVar(SCCVars.TTSAresVoice);
        if (!playTTS || string.IsNullOrEmpty(voice))
            return;

        var rawHeader = Loc.GetString(announcement ?? "rmc-announcement-ares-command", ("message", ""));
        var cleanHeader = FormattedMessage.RemoveMarkupPermissive(rawHeader).Trim();
        var ttsMessage = $"{cleanHeader} {message}";

        _tts.PlayGlobalTTS(ttsMessage, voice, filter, TTSAudioEffect.Ares, isAnnounce: true);
    }
    // Stories-TTS-End

    public override void AnnounceSquad(string message, EntProtoId<SquadTeamComponent> squad, SoundSpecifier? sound = null)
    {
        base.AnnounceSquad(message, squad, sound);

        var filter = Filter.Empty().AddWhereAttachedEntity(e => _squad.IsInSquad(e, squad));

        AnnounceToFilter(message, filter, sound ?? DefaultSquadSound); // Stories-Chat
    }

    public override void AnnounceSquad(
        string message,
        EntityUid squad,
        SoundSpecifier? sound = null,
        RMCAnnouncementOverlay? overlay = null)
    {
        base.AnnounceSquad(message, squad, sound, overlay);

        var filter = Filter.Empty().AddWhereAttachedEntity(e => _squad.IsInSquad(e, squad));

        AnnounceToFilter(message, filter, sound ?? DefaultSquadSound, overlay); // Stories-Chat
    }

    public override void AnnounceSingle(string message, EntityUid receiver, SoundSpecifier? sound = null)
    {
        base.AnnounceSingle(message, receiver, sound);

        if (TryComp(receiver, out ActorComponent? actor))
            AnnounceToFilter(message, Filter.Empty().AddPlayer(actor.PlayerSession), sound); // Stories-Chat
    }

    // Stories-Chat-Start
    private void AnnounceToFilter(
        string message,
        Filter filter,
        SoundSpecifier? sound,
        RMCAnnouncementOverlay? overlay = null,
        string? wrappedMessage = null,
        EntityUid sender = default)
    {
        var plainMessage = FormattedMessage.RemoveMarkupPermissive(message);
        _chatManager.ChatMessageToManyFiltered(filter, ChatChannel.Radio, plainMessage, wrappedMessage ?? message, sender, false, true, null);
        _audio.PlayGlobal(sound, filter, true);
        _announcementOverlay.Show(overlay, filter);
    }
    // Stories-Chat-End
}
