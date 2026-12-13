using Content.Shared._RMC14.Weapons.Ranged.IFF;
using Content.Shared.Access;
using Content.Shared.NPC.Prototypes;
using Content.Shared.Roles;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._RMC14.ERT;

/// <summary>
/// Data-driven definition of an ERT option, including roster, shuttle source, announcements and request checks.
/// </summary>
[Prototype("rmcERTCall")]
public sealed partial class RMCERTCallPrototype : IPrototype
{
    /// <summary>
    /// Prototype id referenced by requests, admin messages, beacons and other ERT configuration.
    /// </summary>
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// Localization id for the response team name shown in admin UI and responder briefings.
    /// </summary>
    [DataField("name", required: true)]
    private LocId _name = default!;

    /// <summary>
    /// Localized display name for this ERT call.
    /// </summary>
    public string Name => Loc.GetString(_name);

    /// <summary>
    /// Optional localization id for the organization responsible for this response team.
    /// </summary>
    [DataField("organization")]
    private LocId? _organization;

    /// <summary>
    /// Localized organization label, or an empty string when this call has no organization.
    /// </summary>
    public string Organization => _organization == null
        ? string.Empty
        : Loc.GetString(_organization.Value);

    /// <summary>
    /// NPC factions assigned to responders spawned for this call.
    /// </summary>
    [DataField]
    public List<ProtoId<NpcFactionPrototype>> NpcFactions = [];

    /// <summary>
    /// Optional IFF faction applied to spawned responders and the staged shuttle.
    /// </summary>
    [DataField]
    public EntProtoId<IFFFactionComponent>? IffFaction;

    /// <summary>
    /// Additional access groups granted to every responder's ID for this call.
    /// </summary>
    [DataField]
    public List<ProtoId<AccessGroupPrototype>> AccessGroups = [];

    /// <summary>
    /// Localization id for the admin UI category this call is grouped under.
    /// </summary>
    [DataField("category")]
    private LocId _category = "rmc-ert-category-response";

    /// <summary>
    /// Localized admin UI category label for this call.
    /// </summary>
    public string Category => Loc.GetString(_category);

    /// <summary>
    /// Whether the call can currently be selected or randomly chosen.
    /// </summary>
    [DataField]
    public bool Enabled = true;

    /// <summary>
    /// Whether admins can select this call directly from the dispatch UI or force-call command.
    /// </summary>
    [DataField]
    public bool AdminSelectable = true;

    /// <summary>
    /// Optional localization id overriding the force-call button label in the admin UI.
    /// </summary>
    [DataField("adminButtonLabel")]
    private LocId? _adminButtonLabel;

    /// <summary>
    /// Localized force-call button label, or null to use the call name.
    /// </summary>
    public string? AdminButtonLabel => _adminButtonLabel == null
        ? null
        : Loc.GetString(_adminButtonLabel.Value);

    /// <summary>
    /// Weighted-random selection weight when admins approve a request without choosing a specific call.
    /// </summary>
    [DataField]
    public int RandomWeight;

    /// <summary>
    /// Request sources that are allowed to create this call.
    /// </summary>
    [DataField]
    public HashSet<RMCERTRequestSource> AllowedSources = [RMCERTRequestSource.Console, RMCERTRequestSource.Admin];

    /// <summary>
    /// Shuttle map loaded for the response team before launch.
    /// </summary>
    [DataField]
    public ResPath? ShuttleMap;

    /// <summary>
    /// Optional mapped grid spawner used to place the shuttle on a physical start pad.
    /// </summary>
    [DataField]
    public EntProtoId? ShuttleSpawner;

    /// <summary>
    /// Optional start pad or spawner marker used to choose where the shuttle is staged.
    /// </summary>
    [DataField]
    public EntProtoId? ShuttleSpawnMarker;

    /// <summary>
    /// Cargo entity prototypes spawned onto the shuttle before recruitment or launch.
    /// </summary>
    [DataField]
    public List<EntProtoId> ShuttleCargo = [];

    /// <summary>
    /// Number of cargo entries to spawn from <see cref="ShuttleCargo"/>.
    /// </summary>
    [DataField]
    public int ShuttleCargoCount;

    /// <summary>
    /// Whether the request should launch automatically after recruitment completes.
    /// </summary>
    [DataField]
    public bool AutoLaunch;

    /// <summary>
    /// Delay in seconds before an automatic launch attempt is made.
    /// </summary>
    [DataField]
    public float LaunchDelay = 10f;

    /// <summary>
    /// Optional FTL travel time override used for this call's shuttle.
    /// </summary>
    [DataField]
    public TimeSpan? ShuttleTravelTime;

    /// <summary>
    /// Landing destination tags this call's shuttle is allowed to use.
    /// </summary>
    [DataField]
    public List<string> LandingTags = [];

    /// <summary>
    /// Landing destination tags this call's shuttle is forbidden from using.
    /// </summary>
    [DataField]
    public List<string> DeniedLandingTags = [];

    /// <summary>
    /// Role definitions used to build the ghost-role recruitment roster.
    /// </summary>
    [DataField]
    public List<RMCERTRoleEntry> Roles = [];

    /// <summary>
    /// Optional announcement hooks for request, dispatch, arrival and failure states.
    /// </summary>
    [DataField]
    public RMCERTAnnouncementSet Announcements = new();

    /// <summary>
    /// Round-state and recruitment requirements that gate this call.
    /// </summary>
    [DataField]
    public RMCERTRequirementSet Requirements = new();

    /// <summary>
    /// Localization ids listed as responder objectives in the ghost-role briefing.
    /// </summary>
    [DataField]
    public List<LocId> Objectives = [];

    /// <summary>
    /// Localization ids listed as notable team features in the ghost-role briefing.
    /// </summary>
    [DataField]
    public List<LocId> Features = [];
}
