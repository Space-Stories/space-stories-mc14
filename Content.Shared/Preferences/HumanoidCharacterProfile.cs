using System.Linq;
using System.Text.RegularExpressions;
using Content.Shared._RMC14.Marines.Roles.Ranks;
using Content.Shared._RMC14.Marines.Squads;
using Content.Shared._RMC14.NamedItems;
using Content.Shared._RMC14.Xenonids.Name;
using Content.Shared.CCVar;
using Content.Shared._Stories.TTS;
using Content.Shared.GameTicking;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Preferences.Loadouts;
using Content.Shared.Roles;
using Content.Shared.Traits;
using Robust.Shared.Collections;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared.Preferences
{
    /// <summary>
    /// Character profile. Looks immutable, but uses non-immutable semantics internally for serialization/code sanity purposes.
    /// </summary>
    [DataDefinition]
    [Serializable, NetSerializable]
    public sealed partial class HumanoidCharacterProfile : ICharacterProfile
    {
        private static readonly Regex RestrictedNameRegex = new("[^А-Яа-яёЁA-Za-z0-9' -]");
        private static readonly Regex ICNameCaseRegex = new(@"^(?<word>\w)|\b(?<word>\w)(?=\w*$)");

        /// <summary>
        /// Job preferences for initial spawn.
        /// </summary>
        [DataField]
        private Dictionary<ProtoId<JobPrototype>, JobPriority> _jobPriorities = new()
        {
            {
                SharedGameTicker.FallbackOverflowJob, JobPriority.High
            }
        };

        /// <summary>
        /// Antags we have opted in to.
        /// </summary>
        [DataField]
        private HashSet<ProtoId<AntagPrototype>> _antagPreferences = new();

        /// <summary>
        /// Enabled traits.
        /// </summary>
        [DataField]
        private HashSet<ProtoId<TraitPrototype>> _traitPreferences = new();

        /// <summary>
        /// When spawning in, decides what type of rank to give based on job. (Also dependent on playtime)
        /// </summary>
        [DataField]
        private Dictionary<ProtoId<JobPrototype>, ProtoId<RankPrototype>?> _rankPreferences = new();

        // Stories-JobVariantPreference-Start
        [DataField]
        private Dictionary<ProtoId<JobPrototype>, string?> _variantPreferences = new();

        public IReadOnlyDictionary<ProtoId<JobPrototype>, string?> VariantPreferences => _variantPreferences;
        // Stories-JobVariantPreference-End

        // Stories-SynthAppearance-Start
        [DataField]
        public HumanoidCharacterAppearance? SynthAppearance { get; private set; }

        [DataField]
        public string SynthName { get; private set; } = string.Empty;
        // Stories-SynthAppearance-End

        /// <summary>
        /// <see cref="_loadouts"/>
        /// </summary>
        public IReadOnlyDictionary<string, RoleLoadout> Loadouts => _loadouts;

        [DataField]
        private Dictionary<string, RoleLoadout> _loadouts = new();

        [DataField]
        public string Name { get; set; } = "John Doe";

        /// <summary>
        /// Detailed text that can appear for the character if <see cref="CCVars.FlavorText"/> is enabled.
        /// </summary>
        [DataField]
        public string FlavorText { get; set; } = string.Empty;

        /// <summary>
        /// Associated <see cref="SpeciesPrototype"/> for this profile.
        /// </summary>
        [DataField]
        public ProtoId<SpeciesPrototype> Species { get; set; } = SharedHumanoidAppearanceSystem.DefaultSpecies;

        [DataField]
        public string Voice { get; set; } = SharedHumanoidAppearanceSystem.DefaultVoice;

        [DataField]
        public int Age { get; set; } = 18;

        [DataField]
        public Sex Sex { get; private set; } = Sex.Male;

        [DataField]
        public Gender Gender { get; private set; } = Gender.Male;

        /// <summary>
        /// <see cref="Appearance"/>
        /// </summary>
        public ICharacterAppearance CharacterAppearance => Appearance;

        /// <summary>
        /// Stores markings, eye colors, etc for the profile.
        /// </summary>
        [DataField]
        public HumanoidCharacterAppearance Appearance { get; set; } = new();

        /// <summary>
        /// When spawning into a round what's the preferred spot to spawn.
        /// </summary>
        [DataField]
        public SpawnPriorityPreference SpawnPriority { get; private set; } = SpawnPriorityPreference.None;

        /// <summary>
        /// When selecting armor from a vendor, what armor is preferred.
        /// </summary>
        [DataField]
        public ArmorPreference ArmorPreference { get; private set; }

        /// <summary>
        /// <see cref="_rankPreferences"/>
        /// </summary>
        public IReadOnlyDictionary<ProtoId<JobPrototype>, ProtoId<RankPrototype>?> RankPreferences => _rankPreferences;

        /// <summary>
        /// When spawning into a squad role, what squad is preferred.
        /// </summary>
        [DataField]
        public EntProtoId<SquadTeamComponent>? SquadPreference { get; private set; }

        /// <summary>
        /// <see cref="_jobPriorities"/>
        /// </summary>
        public IReadOnlyDictionary<ProtoId<JobPrototype>, JobPriority> JobPriorities => _jobPriorities;

        /// <summary>
        /// <see cref="_antagPreferences"/>
        /// </summary>
        public IReadOnlySet<ProtoId<AntagPrototype>> AntagPreferences => _antagPreferences;

        /// <summary>
        /// <see cref="_traitPreferences"/>
        /// </summary>
        public IReadOnlySet<ProtoId<TraitPrototype>> TraitPreferences => _traitPreferences;

        /// <summary>
        /// If we're unable to get one of our preferred jobs do we spawn as a fallback job or do we stay in lobby.
        /// </summary>
        [DataField]
        public PreferenceUnavailableMode PreferenceUnavailable { get; private set; } =
            PreferenceUnavailableMode.StayInLobby;

        [DataField]
        public SharedRMCNamedItems NamedItems { get; private set; } = new();

        [DataField]
        public bool PlaytimePerks { get; private set; } = true;

        [DataField]
        public string XenoPrefix { get; private set; } = string.Empty;

        [DataField]
        public string XenoPostfix { get; private set; } = string.Empty;

        public HumanoidCharacterProfile(
            string name,
            string flavortext,
            string species,
            string voice, // Stories-TTS
            int age,
            Sex sex,
            Gender gender,
            HumanoidCharacterAppearance appearance,
            SpawnPriorityPreference spawnPriority,
            ArmorPreference armorPreference,
            Dictionary<ProtoId<JobPrototype>, ProtoId<RankPrototype>?> rankPreference,
            EntProtoId<SquadTeamComponent>? squadPreference,
            Dictionary<ProtoId<JobPrototype>, JobPriority> jobPriorities,
            PreferenceUnavailableMode preferenceUnavailable,
            HashSet<ProtoId<AntagPrototype>> antagPreferences,
            HashSet<ProtoId<TraitPrototype>> traitPreferences,
            Dictionary<string, RoleLoadout> loadouts,
            SharedRMCNamedItems namedItems,
            bool playtimePerks,
            string xenoPrefix,
            string xenoPostfix,
            Dictionary<ProtoId<JobPrototype>, string?>? variantPreferences = null, // Stories-JobVariantPreference
            HumanoidCharacterAppearance? synthAppearance = null, // Stories-SynthAppearance
            string synthName = "") // Stories-SynthAppearance
        {
            Name = name;
            FlavorText = flavortext;
            Species = species;
            Voice = voice; // Stories-TTS
            Age = age;
            Sex = sex;
            Gender = gender;
            Appearance = appearance;
            SpawnPriority = spawnPriority;
            ArmorPreference = armorPreference;
            _rankPreferences = rankPreference;
            SquadPreference = squadPreference;
            _variantPreferences = variantPreferences ?? new(); // Stories-JobVariantPreference
            SynthAppearance = synthAppearance; // Stories-SynthAppearance
            SynthName = synthName; // Stories-SynthAppearance
            _jobPriorities = jobPriorities;
            PreferenceUnavailable = preferenceUnavailable;
            _antagPreferences = antagPreferences;
            _traitPreferences = traitPreferences;
            _loadouts = loadouts;

            var hasHighPrority = false;
            foreach (var (key, value) in _jobPriorities)
            {
                if (value == JobPriority.Never)
                    _jobPriorities.Remove(key);
                else if (value != JobPriority.High)
                    continue;

                if (hasHighPrority)
                    _jobPriorities[key] = JobPriority.Medium;

                hasHighPrority = true;
            }

            NamedItems = namedItems;
            PlaytimePerks = playtimePerks;
            XenoPrefix = xenoPrefix;
            XenoPostfix = xenoPostfix;
        }

        /// <summary>Copy constructor</summary>
        public HumanoidCharacterProfile(HumanoidCharacterProfile other)
            : this(other.Name,
                other.FlavorText,
                other.Species,
                other.Voice,
                other.Age,
                other.Sex,
                other.Gender,
                other.Appearance.Clone(),
                other.SpawnPriority,
                other.ArmorPreference,
                new Dictionary<ProtoId<JobPrototype>, ProtoId<RankPrototype>?>(other.RankPreferences),
                other.SquadPreference,
                new Dictionary<ProtoId<JobPrototype>, JobPriority>(other.JobPriorities),
                other.PreferenceUnavailable,
                new HashSet<ProtoId<AntagPrototype>>(other.AntagPreferences),
                new HashSet<ProtoId<TraitPrototype>>(other.TraitPreferences),
                new Dictionary<string, RoleLoadout>(other.Loadouts),
                other.NamedItems,
                other.PlaytimePerks,
                other.XenoPrefix,
                other.XenoPostfix)
        {
            _variantPreferences = new Dictionary<ProtoId<JobPrototype>, string?>(other.VariantPreferences); // Stories-JobVariantPreference
            SynthAppearance = other.SynthAppearance?.Clone(); // Stories-SynthAppearance
            SynthName = other.SynthName; // Stories-SynthAppearance
        }

        /// <summary>
        ///     Get the default humanoid character profile, using internal constant values.
        ///     Defaults to <see cref="SharedHumanoidAppearanceSystem.DefaultSpecies"/> for the species.
        /// </summary>
        /// <returns></returns>
        public HumanoidCharacterProfile()
        {
        }

        /// <summary>
        ///     Return a default character profile, based on species.
        /// </summary>
        /// <param name="species">The species to use in this default profile. The default species is <see cref="SharedHumanoidAppearanceSystem.DefaultSpecies"/>.</param>
        /// <returns>Humanoid character profile with default settings.</returns>
        public static HumanoidCharacterProfile DefaultWithSpecies(string? species = null)
        {
            species ??= SharedHumanoidAppearanceSystem.DefaultSpecies;

            return new()
            {
                Species = species,
            };
        }

        // TODO: This should eventually not be a visual change only.
        public static HumanoidCharacterProfile Random(HashSet<string>? ignoredSpecies = null)
        {
            var prototypeManager = IoCManager.Resolve<IPrototypeManager>();
            var random = IoCManager.Resolve<IRobustRandom>();

            var species = random.Pick(prototypeManager
                .EnumeratePrototypes<SpeciesPrototype>()
                .Where(x => ignoredSpecies == null ? x.RoundStart : x.RoundStart && !ignoredSpecies.Contains(x.ID))
                .ToArray()
            ).ID;

            return RandomWithSpecies(species);
        }

        public static HumanoidCharacterProfile RandomWithSpecies(string? species = null)
        {
            species ??= SharedHumanoidAppearanceSystem.DefaultSpecies;

            var prototypeManager = IoCManager.Resolve<IPrototypeManager>();
            var random = IoCManager.Resolve<IRobustRandom>();

            var sex = Sex.Unsexed;
            var age = 18;
            if (prototypeManager.TryIndex<SpeciesPrototype>(species, out var speciesPrototype))
            {
                sex = random.Pick(speciesPrototype.Sexes);
                age = random.Next(speciesPrototype.MinAge, speciesPrototype.OldAge); // people don't look and keep making 119 year old characters with zero rp, cap it at middle aged
            }

            // Stories-TTS-Start
            var voiceId = random.Pick(prototypeManager
                .EnumeratePrototypes<TTSVoicePrototype>()
                .Where(o => CanHaveVoice(o, sex)).ToArray()
            ).ID;
            // Stories-TTS-End

            var gender = Gender.Epicene;

            switch (sex)
            {
                case Sex.Male:
                    gender = Gender.Male;
                    break;
                case Sex.Female:
                    gender = Gender.Female;
                    break;
            }

            var name = GetName(species, gender);

            return new HumanoidCharacterProfile()
            {
                Name = name,
                Sex = sex,
                Age = age,
                Gender = gender,
                Species = species,
                Voice = voiceId, // Stories-TTS
                Appearance = HumanoidCharacterAppearance.Random(species, sex),
            };
        }

        public HumanoidCharacterProfile WithName(string name)
        {
            return new(this) { Name = name };
        }

        public HumanoidCharacterProfile WithFlavorText(string flavorText)
        {
            return new(this) { FlavorText = flavorText };
        }

        public HumanoidCharacterProfile WithAge(int age)
        {
            return new(this) { Age = age };
        }

        public HumanoidCharacterProfile WithSex(Sex sex)
        {
            return new(this) { Sex = sex };
        }

        public HumanoidCharacterProfile WithGender(Gender gender)
        {
            return new(this) { Gender = gender };
        }

        public HumanoidCharacterProfile WithSpecies(string species)
        {
            return new(this) { Species = species };
        }

        // Stories-TTS-Start
        public HumanoidCharacterProfile WithVoice(string voice)
        {
            return new(this) { Voice = voice };
        }
        // Stories-TTS-End

        public HumanoidCharacterProfile WithCharacterAppearance(HumanoidCharacterAppearance appearance)
        {
            return new(this) { Appearance = appearance };
        }

        // Stories-SynthAppearance-Start
        public HumanoidCharacterProfile WithSynthAppearance(HumanoidCharacterAppearance? appearance)
        {
            return new(this) { SynthAppearance = appearance };
        }

        public HumanoidCharacterProfile WithSynthName(string synthName)
        {
            return new(this) { SynthName = synthName };
        }
        // Stories-SynthAppearance-End

        public HumanoidCharacterProfile WithSpawnPriorityPreference(SpawnPriorityPreference spawnPriority)
        {
            return new(this) { SpawnPriority = spawnPriority };
        }

        public HumanoidCharacterProfile WithArmorPreference(ArmorPreference armorPreference)
        {
            return new(this) { ArmorPreference = armorPreference };
        }

        public HumanoidCharacterProfile WithRankPreference(ProtoId<JobPrototype> jobId, ProtoId<RankPrototype>? rankId)
        {
            var dictionary = new Dictionary<ProtoId<JobPrototype>, ProtoId<RankPrototype>?>(_rankPreferences);

            if (rankId == null)
                dictionary.Remove(jobId);
            else
                dictionary[jobId] = rankId;

            return new(this) { _rankPreferences = dictionary };
        }

        // Stories-JobVariantPreference-Start
        public HumanoidCharacterProfile WithVariantPreference(ProtoId<JobPrototype> jobId, string? variantId)
        {
            var dictionary = new Dictionary<ProtoId<JobPrototype>, string?>(_variantPreferences);

            if (variantId == null)
                dictionary.Remove(jobId);
            else
                dictionary[jobId] = variantId;

            return new(this) { _variantPreferences = dictionary };
        }
        // Stories-JobVariantPreference-End

        public HumanoidCharacterProfile WithSquadPreference(EntProtoId<SquadTeamComponent>? squadPreference)
        {
            return new(this) { SquadPreference = squadPreference };
        }

        public HumanoidCharacterProfile WithPlaytimePerks(bool playtimePerks)
        {
            return new(this) { PlaytimePerks = playtimePerks };
        }

        public HumanoidCharacterProfile WithXenoPrefix(string prefix)
        {
            return new(this) { XenoPrefix = prefix };
        }

        public HumanoidCharacterProfile WithXenoPostfix(string postfix)
        {
            return new(this) { XenoPostfix = postfix };
        }

        public HumanoidCharacterProfile WithJobPriorities(IEnumerable<KeyValuePair<ProtoId<JobPrototype>, JobPriority>> jobPriorities)
        {
            var dictionary = new Dictionary<ProtoId<JobPrototype>, JobPriority>(jobPriorities);
            var hasHighPrority = false;

            foreach (var (key, value) in dictionary)
            {
                if (value == JobPriority.Never)
                    dictionary.Remove(key);
                else if (value != JobPriority.High)
                    continue;

                if (hasHighPrority)
                    dictionary[key] = JobPriority.Medium;

                hasHighPrority = true;
            }

            return new(this)
            {
                _jobPriorities = dictionary
            };
        }

        public HumanoidCharacterProfile WithJobPriority(ProtoId<JobPrototype> jobId, JobPriority priority)
        {
            var dictionary = new Dictionary<ProtoId<JobPrototype>, JobPriority>(_jobPriorities);
            if (priority == JobPriority.Never)
            {
                dictionary.Remove(jobId);
            }
            else if (priority == JobPriority.High)
            {
                // There can only ever be one high priority job.
                foreach (var (job, value) in dictionary)
                {
                    if (value == JobPriority.High)
                        dictionary[job] = JobPriority.Medium;
                }

                dictionary[jobId] = priority;
            }
            else
            {
                dictionary[jobId] = priority;
            }

            return new(this)
            {
                _jobPriorities = dictionary,
            };
        }

        public HumanoidCharacterProfile WithPreferenceUnavailable(PreferenceUnavailableMode mode)
        {
            return new(this) { PreferenceUnavailable = mode };
        }

        public HumanoidCharacterProfile WithAntagPreferences(IEnumerable<ProtoId<AntagPrototype>> antagPreferences)
        {
            return new(this)
            {
                _antagPreferences = new (antagPreferences),
            };
        }

        public HumanoidCharacterProfile WithAntagPreference(ProtoId<AntagPrototype> antagId, bool pref)
        {
            var list = new HashSet<ProtoId<AntagPrototype>>(_antagPreferences);
            if (pref)
            {
                list.Add(antagId);
            }
            else
            {
                list.Remove(antagId);
            }

            return new(this)
            {
                _antagPreferences = list,
            };
        }

        public HumanoidCharacterProfile WithTraitPreference(ProtoId<TraitPrototype> traitId, IPrototypeManager protoManager)
        {
            // null category is assumed to be default.
            if (!protoManager.TryIndex(traitId, out var traitProto))
                return new(this);

            var category = traitProto.Category;

            // Category not found so dump it.
            TraitCategoryPrototype? traitCategory = null;

            if (category != null && !protoManager.TryIndex(category, out traitCategory))
                return new(this);

            var list = new HashSet<ProtoId<TraitPrototype>>(_traitPreferences) { traitId };

            if (traitCategory == null || traitCategory.MaxTraitPoints < 0)
            {
                return new(this)
                {
                    _traitPreferences = list,
                };
            }

            var count = 0;
            foreach (var trait in list)
            {
                // If trait not found or another category don't count its points.
                if (!protoManager.TryIndex<TraitPrototype>(trait, out var otherProto) ||
                    otherProto.Category != traitCategory)
                {
                    continue;
                }

                count += otherProto.Cost;
            }

            if (count > traitCategory.MaxTraitPoints && traitProto.Cost != 0)
            {
                return new(this);
            }

            return new(this)
            {
                _traitPreferences = list,
            };
        }

        public HumanoidCharacterProfile WithoutTraitPreference(ProtoId<TraitPrototype> traitId, IPrototypeManager protoManager)
        {
            var list = new HashSet<ProtoId<TraitPrototype>>(_traitPreferences);
            list.Remove(traitId);

            return new(this)
            {
                _traitPreferences = list,
            };
        }

        public string Summary =>
            Loc.GetString(
                "humanoid-character-profile-summary",
                ("name", Name),
                ("gender", Gender.ToString().ToLowerInvariant()),
                ("age", Age)
            );

        public bool MemberwiseEquals(ICharacterProfile maybeOther)
        {
            if (maybeOther is not HumanoidCharacterProfile other) return false;
            if (Name != other.Name) return false;
            if (Age != other.Age) return false;
            if (Sex != other.Sex) return false;
            if (Gender != other.Gender) return false;
            if (Species != other.Species) return false;
            if (PreferenceUnavailable != other.PreferenceUnavailable) return false;
            if (SpawnPriority != other.SpawnPriority) return false;
            if (SquadPreference != other.SquadPreference) return false;
            if (!_jobPriorities.SequenceEqual(other._jobPriorities)) return false;
            if (!_antagPreferences.SequenceEqual(other._antagPreferences)) return false;
            if (!_traitPreferences.SequenceEqual(other._traitPreferences)) return false;
            if (!Loadouts.SequenceEqual(other.Loadouts)) return false;
            if (FlavorText != other.FlavorText) return false;
            if (NamedItems != other.NamedItems) return false;
            if (ArmorPreference != other.ArmorPreference) return false;
            if (!_rankPreferences.SequenceEqual(other._rankPreferences)) return false;
            if (!_variantPreferences.SequenceEqual(other._variantPreferences)) return false; // Stories-JobVariantPreference
            if (SynthAppearance is null != other.SynthAppearance is null) return false; // Stories-SynthAppearance
            if (SynthAppearance != null && other.SynthAppearance != null && !SynthAppearance.MemberwiseEquals(other.SynthAppearance)) return false; // Stories-SynthAppearance
            if (SynthName != other.SynthName) return false; // Stories-SynthAppearance
            if (PlaytimePerks != other.PlaytimePerks) return false;
            if (XenoPrefix != other.XenoPrefix) return false;
            if (XenoPostfix != other.XenoPostfix) return false;
            return Appearance.MemberwiseEquals(other.Appearance);
        }

        public void EnsureValid(ICommonSession session, IDependencyCollection collection)
        {
            var configManager = collection.Resolve<IConfigurationManager>();
            var prototypeManager = collection.Resolve<IPrototypeManager>();
            var compFactory = collection.Resolve<IComponentFactory>();

            if (!prototypeManager.TryIndex(Species, out var speciesPrototype) || speciesPrototype.RoundStart == false)
            {
                Species = SharedHumanoidAppearanceSystem.DefaultSpecies;
                speciesPrototype = prototypeManager.Index(Species);
            }

            var sex = Sex switch
            {
                Sex.Male => Sex.Male,
                Sex.Female => Sex.Female,
                Sex.Unsexed => Sex.Unsexed,
                _ => Sex.Male // Invalid enum values.
            };

            // ensure the species can be that sex and their age fits the founds
            if (!speciesPrototype.Sexes.Contains(sex))
                sex = speciesPrototype.Sexes[0];

            var age = Math.Clamp(Age, speciesPrototype.MinAge, speciesPrototype.MaxAge);

            var gender = Gender switch
            {
                Gender.Epicene => Gender.Epicene,
                Gender.Female => Gender.Female,
                Gender.Male => Gender.Male,
                Gender.Neuter => Gender.Neuter,
                _ => Gender.Epicene // Invalid enum values.
            };

            string name;
            var maxNameLength = configManager.GetCVar(CCVars.MaxNameLength);
            if (string.IsNullOrEmpty(Name))
            {
                name = GetName(Species, gender);
            }
            else if (Name.Length > maxNameLength)
            {
                name = Name[..maxNameLength];
            }
            else
            {
                name = Name;
            }

            name = name.Trim();

            if (configManager.GetCVar(CCVars.RestrictedNames))
            {
                name = RestrictedNameRegex.Replace(name, string.Empty);
            }

            if (configManager.GetCVar(CCVars.ICNameCase))
            {
                // This regex replaces the first character of the first and last words of the name with their uppercase version
                name = ICNameCaseRegex.Replace(name, m => m.Groups["word"].Value.ToUpper());
            }

            if (string.IsNullOrEmpty(name))
            {
                name = GetName(Species, gender);
            }

            // Stories-SynthAppearance-Start
            var synthName = SynthName.Length > maxNameLength ? SynthName[..maxNameLength] : SynthName;
            synthName = synthName.Trim();

            if (configManager.GetCVar(CCVars.RestrictedNames))
            {
                synthName = RestrictedNameRegex.Replace(synthName, string.Empty);
            }

            if (configManager.GetCVar(CCVars.ICNameCase))
            {
                synthName = ICNameCaseRegex.Replace(synthName, m => m.Groups["word"].Value.ToUpper());
            }
            // Stories-SynthAppearance-End

            string flavortext;
            var maxFlavorTextLength = configManager.GetCVar(CCVars.MaxFlavorTextLength);
            if (FlavorText.Length > maxFlavorTextLength)
            {
                flavortext = FormattedMessage.RemoveMarkupOrThrow(FlavorText)[..maxFlavorTextLength];
            }
            else
            {
                flavortext = FormattedMessage.RemoveMarkupOrThrow(FlavorText);
            }

            var appearance = HumanoidCharacterAppearance.EnsureValid(Appearance, Species, Sex);

            // Stories-SynthAppearance-Start
            var synthAppearance = SynthAppearance == null
                ? null
                : HumanoidCharacterAppearance.EnsureValid(SynthAppearance, Species, Sex);
            // Stories-SynthAppearance-End

            var prefsUnavailableMode = PreferenceUnavailable switch
            {
                PreferenceUnavailableMode.StayInLobby => PreferenceUnavailableMode.StayInLobby,
                PreferenceUnavailableMode.SpawnAsOverflow => PreferenceUnavailableMode.StayInLobby,
                _ => PreferenceUnavailableMode.StayInLobby // Invalid enum values.
            };

            var spawnPriority = SpawnPriority switch
            {
                SpawnPriorityPreference.None => SpawnPriorityPreference.None,
                SpawnPriorityPreference.Arrivals => SpawnPriorityPreference.Arrivals,
                SpawnPriorityPreference.Cryosleep => SpawnPriorityPreference.Cryosleep,
                _ => SpawnPriorityPreference.None // Invalid enum values.
            };

            var priorities = new Dictionary<ProtoId<JobPrototype>, JobPriority>(JobPriorities
                .Where(p => prototypeManager.TryIndex<JobPrototype>(p.Key, out var job) && job.SetPreference && p.Value switch
                {
                    JobPriority.Never => false, // Drop never since that's assumed default.
                    JobPriority.Low => true,
                    JobPriority.Medium => true,
                    JobPriority.High => true,
                    _ => false
                }));

            var hasHighPrio = false;
            foreach (var (key, value) in priorities)
            {
                if (value != JobPriority.High)
                    continue;

                if (hasHighPrio)
                    priorities[key] = JobPriority.Medium;
                hasHighPrio = true;
            }

            var antags = AntagPreferences
                .Where(id => prototypeManager.TryIndex(id, out var antag) && antag.SetPreference)
                .ToList();

            var traits = TraitPreferences
                         .Where(prototypeManager.HasIndex)
                         .ToList();

            Name = name;
            FlavorText = flavortext;
            Age = age;
            Sex = sex;
            Gender = gender;
            Appearance = appearance;
            SynthAppearance = synthAppearance; // Stories-SynthAppearance
            SynthName = synthName; // Stories-SynthAppearance
            SpawnPriority = spawnPriority;

            var armorPreference = ArmorPreference switch
            {
                ArmorPreference.Random => ArmorPreference.Random,
                ArmorPreference.Padded => ArmorPreference.Padded,
                ArmorPreference.Padless => ArmorPreference.Padless,
                ArmorPreference.Ridged => ArmorPreference.Ridged,
                ArmorPreference.Carrier => ArmorPreference.Carrier,
                ArmorPreference.Skull => ArmorPreference.Skull,
                ArmorPreference.Smooth => ArmorPreference.Smooth,
                _ => ArmorPreference.Random // Invalid enum values.
            };

            ArmorPreference = armorPreference;

            var ranks = new Dictionary<ProtoId<JobPrototype>, ProtoId<RankPrototype>?>(RankPreferences
                .Where(p => prototypeManager.TryIndex<JobPrototype>(p.Key, out var job) && job.SetRankPreference && p.Value != null));

            _rankPreferences.Clear();

            foreach (var (job, rank) in ranks)
            {
                _rankPreferences.Add(job, rank);
            }

            var validVariants = new Dictionary<ProtoId<JobPrototype>, string?>();
            foreach (var (jobId, variantId) in _variantPreferences)
            {
                if (variantId == null)
                    continue;

                if (prototypeManager.TryIndex(jobId, out JobPrototype? job) &&
                    job.Variants != null &&
                    job.Variants.ContainsKey(variantId))
                {
                    validVariants[jobId] = variantId;
                }
            }
            _variantPreferences = validVariants;

            if (!prototypeManager.TryIndex(SquadPreference, out var squad) ||
                !squad.TryGetComponent(out SquadTeamComponent? team, compFactory) ||
                !team.RoundStart)
            {
                SquadPreference = null;
            }

            _jobPriorities.Clear();

            foreach (var (job, priority) in priorities)
            {
                _jobPriorities.Add(job, priority);
            }

            PreferenceUnavailable = prefsUnavailableMode;

            _antagPreferences.Clear();
            _antagPreferences.UnionWith(antags);

            _traitPreferences.Clear();
            _traitPreferences.UnionWith(GetValidTraits(traits, prototypeManager));

            // Stories-TTS-Start
            prototypeManager.TryIndex<TTSVoicePrototype>(Voice, out var voice);
            if (voice is null || !CanHaveVoice(voice, Sex))
                Voice = SharedHumanoidAppearanceSystem.DefaultSexVoice[sex];
            // Stories-TTS-End

            // Checks prototypes exist for all loadouts and dump / set to default if not.
            var toRemove = new ValueList<string>();

            foreach (var (roleName, loadouts) in _loadouts)
            {
                // Stories-AntiBot-Start
                if (!prototypeManager.HasIndex<RoleLoadoutPrototype>(roleName) ||
                    loadouts.Role.Id != roleName)
                // Stories-AntiBot-End
                {
                    toRemove.Add(roleName);
                    continue;
                }

                loadouts.EnsureValid(this, session, collection);
            }

            foreach (var value in toRemove)
            {
                _loadouts.Remove(value);
            }

            string? ValidateNamedItem(string? itemName)
            {
                return itemName?.Length > 20 ? itemName[..20] : itemName;
            }

            NamedItems = new SharedRMCNamedItems
            {
                PrimaryGunName = ValidateNamedItem(NamedItems.PrimaryGunName),
                SidearmName = ValidateNamedItem(NamedItems.SidearmName),
                HelmetName = ValidateNamedItem(NamedItems.HelmetName),
                ArmorName = ValidateNamedItem(NamedItems.ArmorName),
                SentryName = ValidateNamedItem(NamedItems.SentryName),
            };

            string ValidateXenoName(string xenoName, bool numberEndingAllowed, bool onlyEndWithNumber = false)
            {
                xenoName = xenoName.ToUpperInvariant();
                for (var i = 0; i < xenoName.Length; i++)
                {
                    var c = xenoName[i];

                    var end = i == xenoName.Length - 1;

                    // Number
                    if (end && numberEndingAllowed && c >= '0' && c <= '9' && xenoName.Length > 1)
                        continue;

                    // Not a letter or end isn't a number
                    if ((c < 'A' || c > 'Z') || (end && onlyEndWithNumber && xenoName.Length > 1))
                        return string.Empty;
                }

                return xenoName;
            }

            XenoPrefix = XenoPrefix.Trim();
            XenoPostfix = XenoPostfix.Trim();

            var xenoName = collection.Resolve<IEntityManager>().System<SharedXenoNameSystem>();
            var prefixMax = xenoName.GetMaxXenoPrefixLength(session);
            var postfixMax = xenoName.GetMaxXenoPostfixLength(session);
            if (XenoPrefix.Length > prefixMax)
                XenoPrefix = XenoPrefix[..prefixMax];

            XenoPrefix = ValidateXenoName(XenoPrefix, false);

            if (XenoPrefix.Length > 2)
            {
                XenoPostfix = string.Empty;
            }
            else
            {
                if (XenoPostfix.Length > postfixMax)
                    XenoPostfix = XenoPostfix[..postfixMax];

                XenoPostfix = ValidateXenoName(XenoPostfix, true, !xenoName.AllowPostfixLetterEnding(session));
            }
        }

        // Stories-TTS-Start
        // SHOULD BE NOT PUBLIC, BUT....
        public static bool CanHaveVoice(TTSVoicePrototype voice, Sex sex)
        {
            return voice.RoundStart && sex == Sex.Unsexed || (voice.Sex == sex || voice.Sex == Sex.Unsexed);
        }
        // Stories-TTS-End

        /// <summary>
        /// Takes in an IEnumerable of traits and returns a List of the valid traits.
        /// </summary>
        public List<ProtoId<TraitPrototype>> GetValidTraits(IEnumerable<ProtoId<TraitPrototype>> traits, IPrototypeManager protoManager)
        {
            // Track points count for each group.
            var groups = new Dictionary<string, int>();
            var result = new List<ProtoId<TraitPrototype>>();

            foreach (var trait in traits)
            {
                if (!protoManager.TryIndex(trait, out var traitProto))
                    continue;

                // Always valid.
                if (traitProto.Category == null)
                {
                    result.Add(trait);
                    continue;
                }

                // No category so dump it.
                if (!protoManager.TryIndex(traitProto.Category, out var category))
                    continue;

                var existing = groups.GetOrNew(category.ID);
                existing += traitProto.Cost;

                // Too expensive.
                if (existing > category.MaxTraitPoints)
                    continue;

                groups[category.ID] = existing;
                result.Add(trait);
            }

            return result;
        }

        public ICharacterProfile Validated(ICommonSession session, IDependencyCollection collection)
        {
            var profile = new HumanoidCharacterProfile(this);
            profile.EnsureValid(session, collection);
            return profile;
        }

        // sorry this is kind of weird and duplicated,
        /// working inside these non entity systems is a bit wack
        public static string GetName(string species, Gender gender)
        {
            var namingSystem = IoCManager.Resolve<IEntitySystemManager>().GetEntitySystem<NamingSystem>();
            return namingSystem.GetName(species, gender);
        }

        public override bool Equals(object? obj)
        {
            return ReferenceEquals(this, obj) || obj is HumanoidCharacterProfile other && Equals(other);
        }

        public override int GetHashCode()
        {
            var hashCode = new HashCode();
            hashCode.Add(_jobPriorities);
            hashCode.Add(_antagPreferences);
            hashCode.Add(_traitPreferences);
            hashCode.Add(_loadouts);
            hashCode.Add(Name);
            hashCode.Add(FlavorText);
            hashCode.Add(Species);
            hashCode.Add(Age);
            hashCode.Add((int)Sex);
            hashCode.Add((int)Gender);
            hashCode.Add(Appearance);
            hashCode.Add((int)SpawnPriority);
            hashCode.Add((int)ArmorPreference);
            hashCode.Add(_rankPreferences);
            hashCode.Add(_variantPreferences); // Stories-JobVariantPreference
            hashCode.Add(SynthAppearance); // Stories-SynthAppearance
            hashCode.Add(SynthName); // Stories-SynthAppearance
            hashCode.Add(SquadPreference);
            hashCode.Add((int)PreferenceUnavailable);
            hashCode.Add(NamedItems);
            hashCode.Add(PlaytimePerks);
            hashCode.Add(XenoPrefix);
            hashCode.Add(XenoPostfix);
            return hashCode.ToHashCode();
        }

        public void SetLoadout(RoleLoadout loadout)
        {
            _loadouts[loadout.Role.Id] = loadout;
        }

        public HumanoidCharacterProfile WithLoadout(RoleLoadout loadout)
        {
            // Deep copies so we don't modify the DB profile.
            var copied = new Dictionary<string, RoleLoadout>();

            foreach (var proto in _loadouts)
            {
                if (proto.Key == loadout.Role)
                    continue;

                copied[proto.Key] = proto.Value.Clone();
            }

            copied[loadout.Role] = loadout.Clone();
            var profile = Clone();
            profile._loadouts = copied;
            return profile;
        }

        public RoleLoadout GetLoadoutOrDefault(string id, ICommonSession? session, ProtoId<SpeciesPrototype>? species, IEntityManager entManager, IPrototypeManager protoManager)
        {
            if (!_loadouts.TryGetValue(id, out var loadout))
            {
                loadout = new RoleLoadout(id);
                loadout.SetDefault(this, session, protoManager, force: true);
            }

            loadout.SetDefault(this, session, protoManager);
            return loadout;
        }

        public HumanoidCharacterProfile WithNamedItems(SharedRMCNamedItems named)
        {
            var profile = Clone();
            profile.NamedItems = named;
            return profile;
        }

        public HumanoidCharacterProfile Clone()
        {
            return new HumanoidCharacterProfile(this);
        }
    }
}
