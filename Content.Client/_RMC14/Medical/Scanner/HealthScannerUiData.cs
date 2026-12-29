using System.Globalization;
using Content.Client._RMC14.Medical.HUD;
using Content.Client.Atmos.Rotting;
using Content.Client.Message;
using Content.Shared._RMC14.Chemistry.Reagent;
using Content.Shared._RMC14.Marines.Skills;
using Content.Shared._RMC14.Medical.HUD;
using Content.Shared._RMC14.Medical.HUD.Components;
using Content.Shared._RMC14.Medical.HUD.Systems;
using Content.Shared._RMC14.Medical.Scanner;
using Content.Shared._RMC14.Medical.Unrevivable;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.FixedPoint;
using Content.Shared.IdentityManagement;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Temperature;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client._RMC14.Medical.Scanner;

public sealed partial class HealthScannerUiData
{
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private ISharedPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _protoManager = default!;

    private HealthScannerWindow? _holocardWindow;
    private HealthScanState? _lastState;
    private NetEntity _lastTarget;
    private bool _minimalMode;

    private readonly ShowHolocardIconsSystem _holocardIcons;
    private readonly MobStateSystem _mob;
    private readonly MobThresholdSystem _mobThresholds;
    private readonly RMCReagentSystem _rmcReagent;
    private readonly RottingSystem _rot;
    private readonly SkillsSystem _skills;
    private readonly RMCUnrevivableSystem _unrevivable;

    private readonly Dictionary<EntProtoId<SkillDefinitionComponent>, int> _bloodPackSkill = new() { ["RMCSkillSurgery"] = 1 };
    private readonly Dictionary<EntProtoId<SkillDefinitionComponent>, int> _defibSkill = new() { ["RMCSkillMedical"] = 2 };
    private readonly Dictionary<EntProtoId<SkillDefinitionComponent>, int> _larvaSurgerySkill = new() { ["RMCSkillSurgery"] = 2 };

    private static readonly ProtoId<DamageGroupPrototype> BruteGroup = "Brute";
    private static readonly ProtoId<DamageGroupPrototype> BurnGroup = "Burn";
    private static readonly ProtoId<DamageGroupPrototype> ToxinGroup = "Toxin";
    private static readonly ProtoId<DamageGroupPrototype> AirlossGroup = "Airloss";
    private static readonly ProtoId<DamageGroupPrototype> GeneticGroup = "Genetic";

    public HealthScannerUiData()
    {
        IoCManager.InjectDependencies(this);

        _holocardIcons = _entities.System<ShowHolocardIconsSystem>();
        _mob = _entities.System<MobStateSystem>();
        _mobThresholds = _entities.System<MobThresholdSystem>();
        _rmcReagent = _entities.System<RMCReagentSystem>();
        _rot = _entities.System<RottingSystem>();
        _skills = _entities.System<SkillsSystem>();
        _unrevivable = _entities.System<RMCUnrevivableSystem>();
    }

    public void PopulateHealthScan(HealthScannerWindow window, HealthScanState uiState)
    {
        if (_entities.GetEntity(uiState.Target) is not { Valid: true } target)
            return;

        _lastState = uiState;
        _lastTarget = uiState.Target;

        window.PatientLabel.Text = Loc.GetString("rmc-health-analyzer-patient", ("name", Identity.Name(target, _entities, _player.LocalEntity)));

        // Stories-NewMed-Start
        AddGroup(uiState.Damage, false, window.BruteLabel, Color.FromHex("#DF3E3E"), BruteGroup, Loc.GetString("rmc-health-analyzer-brute"));
        AddGroup(uiState.Damage, false, window.BurnLabel, Color.FromHex("#FFB833"), BurnGroup, Loc.GetString("rmc-health-analyzer-burn"));
        AddGroup(uiState.Damage, false, window.ToxinLabel, Color.FromHex("#25CA4C"), ToxinGroup, Loc.GetString("rmc-health-analyzer-toxin"));
        AddGroup(uiState.Damage, false, window.OxygenLabel, Color.FromHex("#2E93DE"), AirlossGroup, Loc.GetString("rmc-health-analyzer-oxygen"));
        // Stories-NewMed-End

        if (_protoManager.TryIndex<DamageGroupPrototype>(GeneticGroup, out var geneticProto) && uiState.Damage.TryGetDamageInGroup(geneticProto, out var genetic) && genetic > 0)
        {
            window.CloneBox.Visible = true;
            AddGroup(uiState.Damage, false, window.CloneLabel, Color.FromHex("#02c9c0"), GeneticGroup, Loc.GetString("rmc-health-analyzer-clone"));
        }
        else
        {
            window.CloneBox.Visible = false;
        }

        var isPermaDead = false;

        if (_mobThresholds.TryGetIncapThreshold(target, out var threshold))
        {
            var damage = threshold.Value - uiState.Damage.GetTotal();
            window.HealthBar.MinValue = 0;
            window.HealthBar.MaxValue = 100;

            if (_unrevivable.IsPermaDead(target))
            {
                isPermaDead = true;
                window.HealthBar.Value = 100;
                window.HealthBar.ModulateSelfOverride = Color.Red;
                window.HealthBarText.Text = Loc.GetString("rmc-health-analyzer-permadead");
            }
            else
            {
                window.HealthBar.ModulateSelfOverride = null;
                // Scale negative values with how close to death we are - if we have a different crit and dead state
                if (damage < 0 && _mobThresholds.TryGetDeadThreshold(target, out var deadThreshold) &&
                    deadThreshold != threshold)
                    threshold = deadThreshold - threshold;

                var healthValue = damage.Float() / threshold.Value.Float() * 100f;
                window.HealthBar.Value = healthValue;

                var healthString = MathHelper.CloseTo(healthValue, 100) ? "100%" : $"{healthValue:F2}%";
                window.HealthBarText.Text = Loc.GetString("rmc-health-analyzer-healthy", ("percent", healthString));
            }
        }

        window.ChangeHolocardButton.Text = Loc.GetString("ui-health-scanner-holocard-change");
        // Stories-NewMed-Start
        window.MinimalChangeHolocardButton.Text = Loc.GetString("ui-health-scanner-holocard-change");
        window.MinimalModeButton.Text = Loc.GetString("st-scanner-minimal-ui");
        window.MinimalClassicModeButton.Text = Loc.GetString("st-scanner-classic-ui");
        if (_holocardWindow != window)
        {
            _holocardWindow = window;
            window.ChangeHolocardButton.OnPressed += _ => RequestOpenHolocardUi(_lastTarget);
            window.MinimalChangeHolocardButton.OnPressed += _ => RequestOpenHolocardUi(_lastTarget);
            window.MinimalModeButton.OnPressed += _ => ToggleMinimalMode(window);
            window.MinimalClassicModeButton.OnPressed += _ => ToggleMinimalMode(window);
        }

        var canChangeHolocard = _player.LocalEntity is { } viewer &&
            _skills.HasSkill(viewer, HolocardSystem.SkillType, HolocardSystem.MinimumRequiredSkill);
        window.ChangeHolocardButton.Disabled = !canChangeHolocard;
        window.ChangeHolocardButton.ToolTip = canChangeHolocard ? "" : Loc.GetString("ui-holocard-change-insufficient-skill");
        window.MinimalChangeHolocardButton.Disabled = !canChangeHolocard;
        window.MinimalChangeHolocardButton.ToolTip = window.ChangeHolocardButton.ToolTip;

        if (_entities.TryGetComponent(target, out HolocardStateComponent? holocardComponent) &&
            _holocardIcons.TryGetDescription((target, holocardComponent), out var description) &&
            _holocardIcons.TryGetHolocardColor((target, holocardComponent), out var color))
        {
            window.HolocardDescription.Text = description;
            if (window.HolocardPanel.PanelOverride is StyleBoxFlat panel)
                panel.BackgroundColor = color.Value;
            window.MinimalHolocardSwatch.Visible = true;
            window.MinimalHolocardNone.Visible = false;
            if (window.MinimalHolocardSwatch.PanelOverride is StyleBoxFlat swatch)
                swatch.BackgroundColor = color.Value;
        }
        else
        {
            window.HolocardDescription.Text = Loc.GetString("hc-none-description");
            window.HolocardPanel.ModulateSelfOverride = null;
            if (window.HolocardPanel.PanelOverride is StyleBoxFlat panel)
                panel.BackgroundColor = Color.FromHex("#5A4624");
            window.MinimalHolocardSwatch.Visible = false;
            window.MinimalHolocardNone.Visible = true;
        }

        window.FullTopBox.Visible = !_minimalMode;
        window.MinimalTopBox.Visible = _minimalMode;

        window.MinimalConditionRow.Visible = uiState.State == MobState.Dead;
        if (uiState.State == MobState.Dead)
        {
            var condKey = isPermaDead
                ? uiState.HeartBroken ? "st-scanner-cond-heart-rupture" : "st-scanner-cond-permadead"
                : "st-scanner-cond-cardiac-arrest";
            var condColor = isPermaDead ? "#FF4444" : "#33CC33";
            window.MinimalConditionLabel.SetMarkup($"[color={condColor}][bold]{FormattedMessage.EscapeText(Loc.GetString(condKey))}[/bold][/color]");
        }

        var dmgPerGroup = uiState.Damage.GetDamagePerGroup(_protoManager);
        var minBrute = dmgPerGroup.GetValueOrDefault(BruteGroup).Int();
        var minBurn = dmgPerGroup.GetValueOrDefault(BurnGroup).Int();
        var minToxin = dmgPerGroup.GetValueOrDefault(ToxinGroup).Int();
        var minOxy = dmgPerGroup.GetValueOrDefault(AirlossGroup).Int();
        var minClone = dmgPerGroup.GetValueOrDefault(GeneticGroup).Int();
        var minDmgMarkup = $"[color=#DF3E3E][bold]{minBrute}[/bold][/color]  [color=#FFB833][bold]{minBurn}[/bold][/color]  [color=#25CA4C][bold]{minToxin}[/bold][/color]  [color=#2E93DE][bold]{minOxy}[/bold][/color]";
        if (minClone > 0)
            minDmgMarkup += $"  [color=#02C9C0][bold]{minClone}[/bold][/color]";
        window.MinimalDamageLabel.SetMarkup(minDmgMarkup);
        // Stories-NewMed-End

        window.ChemicalsContainer.RemoveAllChildren();

        var anyChemicals = false;
        var anyUnknown = false;
        if (uiState.Chemicals != null)
        {
            foreach (var reagent in uiState.Chemicals.Contents)
            {
                if (!_rmcReagent.TryIndex(reagent.Reagent, out var prototype))
                    continue;

                if (prototype.Unknown && uiState.DetailLevel < HealthScanDetailLevel.BodyScan)
                {
                    // TODO RMC14 these shouldn't be getting sent to the client
                    anyUnknown = true;
                    continue;
                }

                var locId = "rmc-health-analyzer-reagent-listing";
                // Check critical OD first, since critical OD should always also be over OD amount as well
                if (prototype.CriticalOverdose != null && reagent.Quantity > prototype.CriticalOverdose)
                    locId = "rmc-health-analyzer-reagent-listing.critical-overdose";
                else if (prototype.Overdose != null && reagent.Quantity > prototype.Overdose)
                    locId = "rmc-health-analyzer-reagent-listing.overdose";

                var label = new RichTextLabel();
                label.SetMarkupPermissive(Loc.GetString(locId,
                    ("amount", reagent.Quantity.Float().ToString("F1")),
                    ("reagentColor", prototype.SubstanceColor),
                    ("reagentName", prototype.LocalizedName)));
                window.ChemicalsContainer.AddChild(label);
                anyChemicals = true;
            }
        }

        window.UnknownReagentsLabel.SetMarkupPermissive(Loc.GetString("rmc-health-analyzer-unknown-reagents"));
        window.UnknownChemicalsPanel.Visible = anyUnknown;
        window.ChemicalContentsSection.Visible = anyChemicals || anyUnknown;
        window.ChemicalContentsLabel.Visible = anyChemicals;
        window.ChemicalContentsSeparator.Visible = anyChemicals;
        window.ChemicalsContainer.Visible = anyChemicals;

        window.BloodTypeLabel.MinWidth = _minimalMode ? 120 : 160;
        window.BloodTypeLabel.Text = uiState.BloodType != null
            ? Loc.GetString("st-scanner-blood-typed", ("type", uiState.BloodType))
            : Loc.GetString("st-scanner-blood");
        var bloodMsg = new FormattedMessage();
        bloodMsg.PushColor(Color.FromHex("#25B732"));

        var percentage = uiState.MaxBlood == 0 ? 100 : uiState.Blood.Float() / uiState.MaxBlood.Float() * 100f;
        var percentageString = MathHelper.CloseTo(percentage, 100) ? "100%" : $"{percentage:F1}%";
        bloodMsg.AddText($"{percentageString}, {uiState.Blood}cl");
        bloodMsg.Pop();
        window.BloodAmountLabel.SetMessage(bloodMsg);

        if (uiState.Bleeding)
        {
            var bleedKey = _minimalMode ? "st-scanner-tag-short-bleeding" : "st-scanner-tag-bleeding";
            window.Bleeding.SetMarkup($" [bold][color=#DF3E3E]\\[{Loc.GetString(bleedKey)}\\][/color][/bold]");
        }
        else
            window.Bleeding.SetMessage(string.Empty);

        var temperatureMsg = new FormattedMessage();
        if (uiState.Temperature is { } temperatureKelvin)
        {
            if (uiState.UnpredictedTemperature)
            {
                temperatureMsg.AddText("Measuring...");
            }
            else
            {
                var celsius = TemperatureHelpers.KelvinToCelsius(temperatureKelvin);
                var fahrenheit = TemperatureHelpers.KelvinToFahrenheit(temperatureKelvin);
                temperatureMsg.AddText($"{celsius:F1}ºC ({fahrenheit:F1}ºF)");
            }
        }
        else
        {
            temperatureMsg.AddText("None");
        }

        window.BodyTemperatureLabel.SetMessage(temperatureMsg);

        var pulseMsg = new FormattedMessage();
        pulseMsg.AddText(uiState.Pulse);
        window.PulseLabel.SetMessage(pulseMsg);

        // Stories-NewMed-Start
        UpdateCM13ScannerSections(uiState, window, _minimalMode);
        // Stories-NewMed-End

        window.AdviceContainer.RemoveAllChildren();
        if (!isPermaDead && !_minimalMode)
        {
            MedicalAdvice(target, uiState, window);
            var hasAdvice = window.AdviceContainer.ChildCount > 0;
            window.MedicalAdviceSection.Visible = hasAdvice;
            window.MedicalAdviceLabel.Visible = hasAdvice;
            window.MedicalAdviceSeparator.Visible = hasAdvice;
        }
        else
        {
            window.MedicalAdviceSection.Visible = false;
            window.MedicalAdviceLabel.Visible = false;
            window.MedicalAdviceSeparator.Visible = false;
        }
    }

    // Stories-NewMed-Start
    private static void UpdateCM13ScannerSections(HealthScanState uiState, HealthScannerWindow window, bool minimalMode)
    {
        window.AlertsBannerContainer.RemoveAllChildren();
        var showPainCrit = uiState.State == MobState.Alive && uiState.InPainCrit;
        if (showPainCrit)
            AddBanner(window.AlertsBannerContainer, Loc.GetString("st-scanner-banner-pain-crit"), "#B02020");
        if (uiState.HeartBroken)
            AddBanner(window.AlertsBannerContainer, Loc.GetString("st-scanner-banner-heart-ruptured"), "#C02020");
        if (uiState.LungRuptured)
            AddBanner(window.AlertsBannerContainer, Loc.GetString("st-scanner-banner-lung-ruptured"), "#C05018");

        window.LimbsContainer.RemoveAllChildren();
        var hasLimbs = uiState.Limbs != null && uiState.Limbs.Count > 0;
        window.LimbsDamagedSection.Visible = hasLimbs;
        window.LimbsDamagedLabel.Visible = hasLimbs;
        window.LimbsDamagedSeparator.Visible = hasLimbs;
        window.LimbsContainer.Visible = hasLimbs;

        var zoneWidth = minimalMode ? 75 : 95;
        var bruteWidth = minimalMode ? 58 : 75;
        var burnWidth = minimalMode ? 48 : 75;
        var colMargin = minimalMode ? 4 : 8;

        if (hasLimbs && uiState.Limbs != null)
        {
            var header = new BoxContainer
            {
                Orientation = BoxContainer.LayoutOrientation.Horizontal,
                Margin = new Thickness(3, 0, 3, 2),
            };
            header.AddChild(new Label { Text = Loc.GetString("st-scanner-col-limb"), MinWidth = zoneWidth, Modulate = Color.FromHex("#8FA8C8") });
            var bruteHdr = new RichTextLabel { MinWidth = bruteWidth, Margin = new Thickness(0, 0, colMargin, 0) };
            bruteHdr.SetMarkup($"[color=#FF4444][bold]{Loc.GetString("st-scanner-col-brute")}[/bold][/color]");
            header.AddChild(bruteHdr);
            var burnHdr = new RichTextLabel { MinWidth = burnWidth, Margin = new Thickness(0, 0, colMargin, 0) };
            burnHdr.SetMarkup($"[color=#FFB833][bold]{Loc.GetString("st-scanner-col-burn")}[/bold][/color]");
            header.AddChild(burnHdr);
            if (!minimalMode)
            {
                header.AddChild(new Label
                {
                    Text = Loc.GetString("st-scanner-untreated-hint"),
                    HorizontalExpand = true,
                    Align = Label.AlignMode.Right,
                    Modulate = Color.FromHex("#AAAAAA"),
                });
            }
            window.LimbsContainer.AddChild(header);

            var tagPrefix = minimalMode ? "st-scanner-tag-short-" : "st-scanner-tag-";

            for (var i = 0; i < uiState.Limbs.Count; i++)
            {
                var limb = uiState.Limbs[i];
                var rowBg = new PanelContainer
                {
                    PanelOverride = new StyleBoxFlat
                    {
                        BackgroundColor = i % 2 == 0 ? Color.FromHex("#FFFFFF0D") : Color.Transparent,
                        ContentMarginTopOverride = 2,
                        ContentMarginBottomOverride = 2,
                        ContentMarginLeftOverride = 3,
                        ContentMarginRightOverride = 3,
                    },
                };

                var row = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal };
                row.AddChild(new Label { Text = Loc.GetString($"st-zone-{limb.Name.ToLowerInvariant()}"), MinWidth = zoneWidth });

                if (limb.Missing)
                {
                    var miss = new RichTextLabel();
                    miss.SetMarkup($"[color=#FF3333][bold]{Loc.GetString("st-scanner-missing")}[/bold][/color]");
                    row.AddChild(miss);
                }
                else
                {
                    var bruteInt = (int) MathF.Round(limb.Brute.Float());
                    var burnInt = (int) MathF.Round(limb.Burn.Float());
                    var bruteText = !limb.Bandaged && limb.Brute > FixedPoint2.Zero && !limb.Robotic
                        ? $"{{{bruteInt}}}"
                        : $"{bruteInt}";
                    var bruteColor = limb.Brute > FixedPoint2.Zero ? "#FF4444" : "#FFFFFF";
                    var bruteLbl = new RichTextLabel { MinWidth = bruteWidth, Margin = new Thickness(0, 0, colMargin, 0) };
                    bruteLbl.SetMarkup($"[color={bruteColor}]{bruteText}[/color]");
                    row.AddChild(bruteLbl);

                    var burnText = !limb.Salved && limb.Burn > FixedPoint2.Zero && !limb.Robotic
                        ? $"{{{burnInt}}}"
                        : $"{burnInt}";
                    var burnColor = limb.Burn > FixedPoint2.Zero ? "#FFB833" : "#FFFFFF";
                    var burnLbl = new RichTextLabel { MinWidth = burnWidth, Margin = new Thickness(0, 0, colMargin, 0) };
                    burnLbl.SetMarkup($"[color={burnColor}]{burnText}[/color]");
                    row.AddChild(burnLbl);

                    var statusTags = new System.Text.StringBuilder();
                    if (limb.Bleeding) statusTags.Append($"[color=#FF3333][bold]\\[{Loc.GetString(tagPrefix + "bleeding")}\\][/bold][/color] ");
                    if (limb.InternalBleeding) statusTags.Append($"[color=#FF3333][bold]\\[{Loc.GetString(tagPrefix + "ib")}\\][/bold][/color] ");
                    if (limb.Broken) statusTags.Append($"[color=#FFFFFF][bold]\\[{Loc.GetString(tagPrefix + "fractured")}\\][/bold][/color] ");
                    if (limb.Splinted) statusTags.Append($"[color=#33FF33][bold]\\[{Loc.GetString(tagPrefix + "splinted")}\\][/bold][/color] ");
                    if (limb.ThirdDegreeBurns) statusTags.Append($"[color=#FF3333][bold]\\[{Loc.GetString(tagPrefix + "third-degree")}\\][/bold][/color] ");
                    if (limb.Eschar) statusTags.Append($"[color=#FF3333][bold]\\[{Loc.GetString(tagPrefix + "eschar")}\\][/bold][/color] ");
                    if (limb.Robotic)
                    {
                        var cyberTag = Loc.GetString(limb.UncalibratedProsthetic
                            ? tagPrefix + "cybernetic-broken"
                            : tagPrefix + "cybernetic");
                        statusTags.Append(limb.UncalibratedProsthetic
                            ? $"[color=#FF3333][bold]\\[{cyberTag}\\][/bold][/color] "
                            : $"[color=#33CC33][bold]\\[{cyberTag}\\][/bold][/color] ");
                    }
                    if (limb.OpenIncision) statusTags.Append($"[color=#FF3333][bold]\\[{Loc.GetString(tagPrefix + "incision")}\\][/bold][/color] ");
                    if (limb.EmbeddedCount > 0) statusTags.Append($"[color=#FFFFFF][bold]\\[{Loc.GetString(tagPrefix + "embedded", ("count", limb.EmbeddedCount))}\\][/bold][/color] ");

                    if (statusTags.Length > 0)
                    {
                        var tagsLbl = new RichTextLabel { HorizontalExpand = true };
                        tagsLbl.SetMarkup(statusTags.ToString().TrimEnd());
                        row.AddChild(tagsLbl);
                    }
                }

                rowBg.AddChild(row);
                window.LimbsContainer.AddChild(rowBg);
            }
        }

        window.OrgansContainer.RemoveAllChildren();
        var hasOrgans = uiState.DetailLevel >= HealthScanDetailLevel.BodyScan &&
                        uiState.Organs != null &&
                        uiState.Organs.Count > 0;
        window.OrgansDamagedSection.Visible = hasOrgans;
        window.OrgansDamagedLabel.Visible = hasOrgans;
        window.OrgansDamagedSeparator.Visible = hasOrgans;
        window.OrgansContainer.Visible = hasOrgans;

        if (hasOrgans && uiState.Organs != null)
        {
            foreach (var organ in uiState.Organs)
            {
                var row = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal };
                row.AddChild(new Label { Text = Loc.GetString($"st-organ-{organ.Name.ToLowerInvariant()}"), MinWidth = 100 });
                var color = organ.Status == "Bruised" ? "#FFB833" : "#FF3333";
                var statusText = Loc.GetString($"st-organ-status-{organ.Status.ToLowerInvariant()}");
                var statusSummary = FormattedMessage.EscapeText(Loc.GetString("st-scanner-organ-status", ("status", statusText), ("damage", $"{organ.Damage:F0}")));
                var lbl = new RichTextLabel();
                var robo = organ.Robotic ? $" [color=#5599FF][bold]{FormattedMessage.EscapeText(Loc.GetString("st-scanner-organ-robotic"))}[/bold][/color]" : "";
                lbl.SetMarkup($"[color={color}][bold]{statusSummary}[/bold][/color]{robo}");
                row.AddChild(lbl);
                window.OrgansContainer.AddChild(row);
            }
        }
    }

    private static void AddBanner(BoxContainer container, string text, string hexColor)
    {
        var panel = new PanelContainer
        {
            Margin = new Thickness(0, 2),
            PanelOverride = new StyleBoxFlat
            {
                BackgroundColor = Color.FromHex(hexColor),
                ContentMarginTopOverride = 3,
                ContentMarginBottomOverride = 3,
                ContentMarginLeftOverride = 6,
                ContentMarginRightOverride = 6,
            },
        };
        var lbl = new RichTextLabel { HorizontalAlignment = Control.HAlignment.Center };
        lbl.SetMarkup($"[bold]{FormattedMessage.EscapeText(text)}[/bold]");
        panel.AddChild(lbl);
        container.AddChild(panel);
    }
    // Stories-NewMed-End

    private void ToggleMinimalMode(HealthScannerWindow window)
    {
        _minimalMode = !_minimalMode;
        if (_minimalMode)
        {
            window.MinSize = new System.Numerics.Vector2(400, 400);
            window.SetWidth = 420;
        }
        else
        {
            window.MinSize = new System.Numerics.Vector2(560, 620);
            window.SetWidth = 580;
        }

        if (_lastState is { } lastState)
            PopulateHealthScan(window, lastState);
    }

    private void RequestOpenHolocardUi(NetEntity target)
    {
        if (_player.LocalEntity is not null && _entities.GetEntity(target) is { Valid: true })
            _entities.EntityNetManager.SendSystemNetworkMessage(new OpenHolocardFromScanEvent(target));
    }

    private void AddGroup(DamageSpecifier damageSpec, bool hasUntreated, RichTextLabel label, Color color, ProtoId<DamageGroupPrototype> group, string labelStr)
    {
        var msg = new FormattedMessage();
        msg.AddText($"{labelStr}: ");
        msg.PushColor(color);

        var damage = damageSpec.GetDamagePerGroup(_protoManager).GetValueOrDefault(group)
            .Int()
            .ToString(CultureInfo.InvariantCulture);
        msg.AddText(hasUntreated
            ? $"{{{damage}}}"
            : $"{damage}");

        msg.Pop();
        label.SetMessage(msg);
    }

    private void MedicalAdvice(EntityUid target, HealthScanState uiState, HealthScannerWindow window)
    {
        if (_player.LocalEntity is not { } viewer)
            return;

        // Stories-NewMed-Start
        var spriteSys = _entities.System<SpriteSystem>();
        var syringeIcon = new SpriteSpecifier.Texture(new ResPath("/Textures/_Stories/Interface/MedicalAdvice/syringe.png"));
        var traumaIcon = new SpriteSpecifier.Texture(new ResPath("/Textures/_Stories/Interface/MedicalAdvice/bandage.png"));
        var ointmentIcon = new SpriteSpecifier.Texture(new ResPath("/Textures/_Stories/Interface/MedicalAdvice/bandage.png"));
        var bloodIcon = new SpriteSpecifier.Texture(new ResPath("/Textures/_Stories/Interface/MedicalAdvice/droplet.png"));
        var defibIcon = new SpriteSpecifier.Texture(new ResPath("/Textures/_Stories/Interface/MedicalAdvice/bolt.png"));
        var splintIcon = new SpriteSpecifier.Texture(new ResPath("/Textures/_Stories/Interface/MedicalAdvice/bone.png"));
        var scalpelIcon = new SpriteSpecifier.Texture(new ResPath("/Textures/_Stories/Interface/MedicalAdvice/scalpel.png"));
        var hemostatIcon = new SpriteSpecifier.Texture(new ResPath("/Textures/_Stories/Interface/MedicalAdvice/wrench.png"));
        var cauteryIcon = new SpriteSpecifier.Texture(new ResPath("/Textures/_Stories/Interface/MedicalAdvice/warning.png"));
        var boneGelIcon = new SpriteSpecifier.Texture(new ResPath("/Textures/_Stories/Interface/MedicalAdvice/bone.png"));
        var drillIcon = new SpriteSpecifier.Texture(new ResPath("/Textures/_Stories/Interface/MedicalAdvice/wrench.png"));
        var foodIcon = new SpriteSpecifier.Texture(new ResPath("/Textures/_Stories/Interface/MedicalAdvice/utensils.png"));
        var heartIcon = new SpriteSpecifier.Texture(new ResPath("/Textures/_Stories/Interface/MedicalAdvice/heart.png"));

        var groups = uiState.Damage.GetDamagePerGroup(_protoManager);
        var brute = groups.GetValueOrDefault(BruteGroup);
        var burn = groups.GetValueOrDefault(BurnGroup);
        var toxin = groups.GetValueOrDefault(ToxinGroup);
        var airloss = groups.GetValueOrDefault(AirlossGroup);

        var hasBruteWounds = uiState.HasUntreatedBrute;
        var hasBurnWounds = uiState.HasUntreatedBurn;

        var roboBrute = 0f;
        var roboBurn = 0f;
        var hasEmbedded = false;
        if (uiState.Limbs != null)
        {
            foreach (var limb in uiState.Limbs)
            {
                if (limb.Robotic)
                {
                    roboBrute += limb.Brute.Float();
                    roboBurn += limb.Burn.Float();
                }
                if (limb.EmbeddedCount > 0)
                    hasEmbedded = true;
            }
        }

        if (roboBrute > 20f)
            AddAdvice(spriteSys, Loc.GetString("st-advice-robo-brute"), cauteryIcon, Color.FromHex("#FF4444"), window);
        if (roboBurn > 20f)
            AddAdvice(spriteSys, Loc.GetString("st-advice-robo-burn"), cauteryIcon, Color.FromHex("#FFB833"), window);
        if (hasEmbedded)
            AddAdvice(spriteSys, Loc.GetString("st-advice-embedded"), drillIcon, Color.FromHex("#FF4444"), window);

        if (uiState.State == MobState.Dead)
        {
            if (_mobThresholds.TryGetDeadThreshold(target, out var deadThreshold))
            {
                var totalDmg = uiState.Damage.GetTotal();
                if (deadThreshold > totalDmg || (deadThreshold - 20 <= totalDmg && !hasBruteWounds && !hasBurnWounds))
                {
                    var key = deadThreshold - 20 <= totalDmg && !hasBruteWounds && !hasBurnWounds
                        ? "st-advice-defib-repeated"
                        : "st-advice-defib";
                    var text = Loc.GetString(key);
                    if (!_skills.HasAllSkills(viewer, _defibSkill))
                        text = $"[color=#858585]{text}[/color]";
                    AddAdvice(spriteSys, text, defibIcon, Color.FromHex("#FFE040"), window);
                }
                else
                {
                    if (brute > 30)
                        AddAdvice(spriteSys, Loc.GetString("st-advice-trauma-kit"), traumaIcon, null, window);
                    if (burn > 30)
                        AddAdvice(spriteSys, Loc.GetString("st-advice-burn-kit"), ointmentIcon, null, window);
                    if (deadThreshold + 50 < totalDmg && GetReagentAmount(uiState, "CMEpinephrine") < 1f)
                        AddAdvice(spriteSys, Loc.GetString("st-advice-epinephrine"), syringeIcon, Color.FromHex("#6BD43C"), window);
                }
            }

            AddAdvice(spriteSys, Loc.GetString("st-advice-cpr"), bloodIcon, Color.FromHex("#58B4E8"), window);
        }

        if (_entities.TryGetComponent(target, out HolocardStateComponent? holocardComponent) &&
            holocardComponent.HolocardStatus == HolocardStatus.Xeno)
        {
            var larvaSurgery = Loc.GetString("st-advice-larva-surgery");
            if (!_skills.HasAllSkills(viewer, _larvaSurgerySkill))
                larvaSurgery = $"[color=#858585]{larvaSurgery}[/color]";
            AddAdvice(spriteSys, larvaSurgery, scalpelIcon, Color.FromHex("#C060E0"), window);
        }

        if (hasBruteWounds)
            AddAdvice(spriteSys, Loc.GetString("st-advice-trauma-kit"), traumaIcon, null, window);
        if (hasBurnWounds)
            AddAdvice(spriteSys, Loc.GetString("st-advice-burn-kit"), ointmentIcon, null, window);

        var bloodPercent = uiState.MaxBlood == 0 ? 1f : uiState.Blood.Float() / uiState.MaxBlood.Float();
        if (bloodPercent < 0.85f)
        {
            var bloodPack = Loc.GetString("st-advice-blood-pack");
            if (!_skills.HasAllSkills(viewer, _bloodPackSkill))
                bloodPack = $"[color=#858585]{bloodPack}[/color]";
            AddAdvice(spriteSys, bloodPack, bloodIcon, null, window);
        }
        if (uiState.Blood.Float() <= 500f && GetReagentAmount(uiState, "Nutriment") <= 0f)
            AddAdvice(spriteSys, Loc.GetString("st-advice-food"), foodIcon, Color.White, window);

        if (uiState.State != MobState.Dead)
        {
            if (toxin > 10 && GetReagentAmount(uiState, "CMDylovene") < 5f)
                AddAdvice(spriteSys, Loc.GetString("st-advice-dylovene"), syringeIcon, Color.FromHex("#3FC92A"), window);

            var hasBrainDmg = false;
            var hasEyeDmg = false;
            var hasAnyOrganDmg = uiState.Organs != null && uiState.Organs.Count > 0;
            if (uiState.Organs != null)
            {
                foreach (var organ in uiState.Organs)
                {
                    if (organ.Name == "Brain") hasBrainDmg = true;
                    if (organ.Name == "Eyes") hasEyeDmg = true;
                }
            }

            if ((toxin > 50 || (airloss > 50 && uiState.Blood.Float() > 400f) || hasBrainDmg || hasAnyOrganDmg) &&
                GetReagentAmount(uiState, "STPeridaxon") < 5f)
            {
                AddAdvice(spriteSys, Loc.GetString("st-advice-peridaxon"), syringeIcon, Color.FromHex("#AAAAAA"), window);
            }

            if (airloss > 10 && _mob.IsCritical(target))
                AddAdvice(spriteSys, Loc.GetString("st-advice-cpr-crit"), bloodIcon, Color.FromHex("#58B4E8"), window);
            if (airloss > 50 && GetReagentAmount(uiState, "CMDexalin") < 3f)
                AddAdvice(spriteSys, Loc.GetString("st-advice-dexalin"), syringeIcon, Color.FromHex("#5887D5"), window);

            if (burn > 30 && GetReagentAmount(uiState, "CMKelotane") < 3f)
                AddAdvice(spriteSys, Loc.GetString("st-advice-kelotane"), syringeIcon, Color.FromHex("#F5E123"), window);
            if (brute > 30 && GetReagentAmount(uiState, "CMBicaridine") < 3f)
                AddAdvice(spriteSys, Loc.GetString("st-advice-bicaridine"), syringeIcon, Color.FromHex("#ED4847"), window);

            if (_mob.IsCritical(target) && GetReagentAmount(uiState, "CMInaprovaline") < 5f)
                AddAdvice(spriteSys, Loc.GetString("st-advice-inaprovaline"), syringeIcon, Color.FromHex("#B060FF"), window);

            var hasParacetamol = GetReagentAmount(uiState, "STParacetamol") > 0f;
            var hasPain = !string.IsNullOrEmpty(uiState.PainLevel) && uiState.PainLevel is not ("None" or "Numb");
            if (hasPain && !hasParacetamol && GetReagentAmount(uiState, "STTramadol") < 3f)
                AddAdvice(spriteSys, Loc.GetString("st-advice-tramadol"), syringeIcon, Color.White, window);
            if (hasParacetamol)
                AddAdvice(spriteSys, Loc.GetString("st-advice-no-tramadol"), cauteryIcon, Color.FromHex("#FF4444"), window);

            if (hasBrainDmg && GetReagentAmount(uiState, "STAlkysine") < 3f)
                AddAdvice(spriteSys, Loc.GetString("st-advice-alkysine"), syringeIcon, Color.FromHex("#43998F"), window);
            if (hasEyeDmg && GetReagentAmount(uiState, "CMImidazoline") < 3f)
                AddAdvice(spriteSys, Loc.GetString("st-advice-imidazoline"), syringeIcon, Color.FromHex("#88DDFF"), window);
        }

        if (uiState.Limbs != null)
        {
            var needIb = false;
            var needFracture = false;
            var needEschar = false;
            var needThirdDegree = false;
            var needIncision = false;
            var needMissing = false;
            var needCybernetic = false;

            foreach (var limb in uiState.Limbs)
            {
                if (limb.InternalBleeding) needIb = true;
                if (limb.Broken && !limb.Splinted) needFracture = true;
                if (limb.Eschar) needEschar = true;
                if (limb.ThirdDegreeBurns && !limb.Eschar) needThirdDegree = true;
                if (limb.OpenIncision) needIncision = true;
                if (limb.Missing) needMissing = true;
                if (limb.UncalibratedProsthetic) needCybernetic = true;
            }

            if (needIb) AddAdvice(spriteSys, Loc.GetString("st-scanner-advice-ib"), hemostatIcon, Color.FromHex("#FF4444"), window);
            if (needFracture) AddAdvice(spriteSys, Loc.GetString("st-scanner-advice-fracture"), splintIcon, Color.FromHex("#FFB833"), window);
            if (needEschar) AddAdvice(spriteSys, Loc.GetString("st-scanner-advice-eschar"), scalpelIcon, Color.FromHex("#FFB833"), window);
            if (needThirdDegree) AddAdvice(spriteSys, Loc.GetString("st-scanner-advice-third-degree"), boneGelIcon, Color.FromHex("#FFB833"), window);
            if (needIncision) AddAdvice(spriteSys, Loc.GetString("st-scanner-advice-incision"), cauteryIcon, Color.FromHex("#FF4444"), window);
            if (needMissing) AddAdvice(spriteSys, Loc.GetString("st-scanner-advice-missing"), scalpelIcon, Color.FromHex("#FF4444"), window);
            if (needCybernetic) AddAdvice(spriteSys, Loc.GetString("st-scanner-advice-cybernetic"), drillIcon, Color.FromHex("#FFB833"), window);
        }

        if (uiState.HeartBroken)
            AddAdvice(spriteSys, Loc.GetString("st-scanner-advice-heart"), heartIcon, Color.FromHex("#FF4444"), window);
        if (uiState.LungRuptured)
            AddAdvice(spriteSys, Loc.GetString("st-scanner-advice-lungs"), heartIcon, Color.FromHex("#FF4444"), window);
        // Stories-NewMed-End
    }

    // Stories-NewMed-Start
    private static float GetReagentAmount(HealthScanState uiState, string prototypeId)
    {
        if (uiState.Chemicals == null)
            return 0f;

        var total = 0f;
        foreach (var entry in uiState.Chemicals.Contents)
        {
            if (entry.Reagent.Prototype == prototypeId)
                total += entry.Quantity.Float();
        }

        return total;
    }

    private static void AddAdvice(
        SpriteSystem spriteSys,
        string text,
        SpriteSpecifier icon,
        Color? tint,
        HealthScannerWindow window)
    {
        var row = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 6,
            Margin = new Thickness(0, 2),
        };
        var tex = new TextureRect
        {
            Texture = spriteSys.Frame0(icon),
            Stretch = TextureRect.StretchMode.KeepAspectCentered,
            MinSize = new System.Numerics.Vector2(16, 16),
            MaxSize = new System.Numerics.Vector2(16, 16),
            Margin = new Thickness(0, 2, 0, 0),
            VerticalAlignment = Control.VAlignment.Top,
            ModulateSelfOverride = tint ?? Color.White,
        };
        var label = new RichTextLabel
        {
            HorizontalExpand = true,
            VerticalAlignment = Control.VAlignment.Stretch,
        };
        label.SetMarkupPermissive(text);
        row.AddChild(tex);
        row.AddChild(label);
        window.AdviceContainer.AddChild(row);
    }
    // Stories-NewMed-End
}
