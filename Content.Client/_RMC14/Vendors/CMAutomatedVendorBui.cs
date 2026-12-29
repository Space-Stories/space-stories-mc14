using System.Linq;
using System.Numerics;
using Content.Shared._RMC14.Holiday;
using Content.Shared._RMC14.Marines.Roles.Ranks;
using Content.Shared._RMC14.Medical.IV;
using Content.Shared._RMC14.Medical.Refill;
using Content.Shared._RMC14.Vendors;
using Content.Shared.Chemistry;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.Interaction.Components;
using Content.Shared.Mind;
using Content.Shared.Roles.Jobs;
using Content.Shared.Stacks;
using JetBrains.Annotations;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;
using static System.StringComparison;
using static Robust.Client.UserInterface.Controls.LineEdit;

namespace Content.Client._RMC14.Vendors;

[UsedImplicitly]
public sealed partial class CMAutomatedVendorBui : BoundUserInterface
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private IResourceCache _resource = default!;

    private readonly AppearanceSystem _appearance;
    private readonly SharedJobSystem _job;
    private readonly SharedMindSystem _mind;
    private readonly SharedRankSystem _rank;
    private readonly SharedRMCHolidaySystem _rmcHoliday;
    private readonly SpriteSystem _sprite;

    private CMAutomatedVendorWindow? _window;

    public CMAutomatedVendorBui(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
        _appearance = EntMan.System<AppearanceSystem>();
        _job = EntMan.System<SharedJobSystem>();
        _mind = EntMan.System<SharedMindSystem>();
        _rmcHoliday = EntMan.System<SharedRMCHolidaySystem>();
        _rank = EntMan.System<SharedRankSystem>();
        _sprite = EntMan.System<SpriteSystem>();
    }

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<CMAutomatedVendorWindow>();
        _window.Title = EntMan.GetComponentOrNull<MetaDataComponent>(Owner)?.EntityName ?? "ASRS Vendor";
        _window.ReagentsBar.ForegroundStyleBoxOverride = new StyleBoxFlat(Color.FromHex("#AF7F38"));

        if (EntMan.TryGetComponent(Owner, out CMAutomatedVendorComponent? vendor))
            RebuildSections(vendor, EntMan.GetComponentOrNull<CMVendorUserComponent>(_player.LocalEntity));

        _window.Search.OnTextChanged += OnSearchChanged;
        Refresh();
    }

    private bool NeedsSectionRebuild(CMAutomatedVendorComponent vendor)
    {
        if (_window == null)
            return false;

        if (_window.Sections.ChildCount != vendor.Sections.Count)
            return true;

        for (var sectionIndex = 0; sectionIndex < vendor.Sections.Count; sectionIndex++)
        {
            if (_window.Sections.GetChild(sectionIndex) is not CMAutomatedVendorSection uiSection ||
                uiSection.Entries.ChildCount != vendor.Sections[sectionIndex].Entries.Count)
            {
                return true;
            }
        }

        return false;
    }

    private void RebuildSections(CMAutomatedVendorComponent vendor, CMVendorUserComponent? user)
    {
        if (_window == null)
            return;

        _window.Sections.RemoveAllChildren();

        for (var sectionIndex = 0; sectionIndex < vendor.Sections.Count; sectionIndex++)
        {
            var section = vendor.Sections[sectionIndex];
            var uiSection = new CMAutomatedVendorSection { Section = section };
            uiSection.Label.SetMessage(GetSectionName(user, section));
            uiSection.Visible = IsSectionValid(section);

            for (var entryIndex = 0; entryIndex < section.Entries.Count; entryIndex++)
            {
                var entry = section.Entries[entryIndex];
                var uiEntry = new CMAutomatedVendorEntry();

                if (_prototype.TryIndex(entry.Id, out var entity))
                {
                    // Stories-VendorIconFix-Start
                    PopulateVendorIcon(entity, uiEntry.IconContainer);
                    // Stories-VendorIconFix-End

                    uiEntry.Panel.Button.Label.Text = entry.Name?.Replace("\\n", "\n") ?? entity.Name;

                    var name = entity.Name;
                    var color = CMAutomatedVendorPanel.DefaultColor;
                    var borderColor = CMAutomatedVendorPanel.DefaultBorderColor;
                    var hoverColor = CMAutomatedVendorPanel.DefaultBorderColor;
                    if (section.TakeAll != null || section.TakeOne != null)
                    {
                        name = $"Mandatory: {name}";
                        color = Color.FromHex("#251A0C");
                        borderColor = Color.FromHex("#805300");
                        hoverColor = Color.FromHex("#805300");
                    }
                    else if (entry.Recommended)
                    {
                        uiEntry.Panel.Button.Label.Text = $"★ {uiEntry.Panel.Button.Label.Text}";
                        name = $"Recommended: {name}";
                        color = Color.FromHex("#102919");
                        borderColor = Color.FromHex("#3A9B52");
                        hoverColor = Color.FromHex("#3A9B52");
                    }

                    uiEntry.Panel.Color = color;
                    uiEntry.Panel.BorderColor = borderColor;
                    uiEntry.Panel.HoveredColor = hoverColor;

                    var msg = new FormattedMessage();
                    msg.AddText(name);
                    msg.PushNewline();

                    if (!string.IsNullOrWhiteSpace(entity.Description))
                        msg.AddText(entity.Description);

                    var tooltip = new Tooltip();
                    tooltip.SetMessage(msg);

                    uiEntry.TooltipLabel.ToolTip = entity.Description;
                    uiEntry.TooltipLabel.TooltipDelay = 0;
                    uiEntry.TooltipLabel.TooltipSupplier = _ => tooltip;

                    var sectionI = sectionIndex;
                    var entryI = entryIndex;
                    var linkedEntryIndexes = new List<int>();

                    foreach (var linkedEntry in entry.LinkedEntries)
                    {
                        var linkedEntryIndex = 0;
                        foreach (var vendorEntry in section.Entries)
                        {
                            if (vendorEntry.Id == linkedEntry)
                                linkedEntryIndexes.Add(linkedEntryIndex);

                            linkedEntryIndex++;
                        }
                    }

                    uiEntry.Panel.Button.OnPressed += _ => OnButtonPressed(sectionI, entryI, linkedEntryIndexes);
                }

                uiSection.Entries.AddChild(uiEntry);
            }

            _window.Sections.AddChild(uiSection);
        }
    }

    // Stories-VendorIconFix-Start
    private void PopulateVendorIcon(EntityPrototype entity, Control iconContainer)
    {
        iconContainer.RemoveAllChildren();

        if (entity.TryGetComponent<IconComponent>("Icon", out _))
        {
            iconContainer.AddChild(new TextureRect
            {
                Texture = _sprite.GetPrototypeIcon(entity).Default,
                Stretch = TextureRect.StretchMode.KeepAspectCentered,
                SetSize = new Vector2(32, 32),
            });
            return;
        }

        if (!entity.Components.ContainsKey("Sprite"))
            return;

        var dummy = EntMan.Spawn(entity.ID, MapCoordinates.Nullspace);
        try
        {
            if (!EntMan.TryGetComponent<SpriteComponent>(dummy, out var spriteComp))
                return;

            if (EntMan.TryGetComponent<SolutionContainerManagerComponent>(dummy, out var solMan) &&
                solMan.Solutions != null)
            {
                if (EntMan.TryGetComponent<SolutionContainerVisualsComponent>(dummy, out var solVis))
                {
                    string? solKey = null;
                    Solution? sol = null;
                    if (!string.IsNullOrEmpty(solVis.SolutionName))
                    {
                        foreach (var (key, candidate) in solMan.Solutions)
                        {
                            if (key == solVis.SolutionName)
                            {
                                solKey = key;
                                sol = candidate;
                                break;
                            }
                        }
                    }

                    if (sol == null)
                    {
                        foreach (var (key, candidate) in solMan.Solutions)
                        {
                            if (candidate.Volume > 0)
                            {
                                solKey = key;
                                sol = candidate;
                                break;
                            }
                        }
                    }

                    if (sol != null && solKey != null && sol.MaxVolume > 0)
                    {
                        var fraction = Math.Clamp(sol.Volume.Float() / sol.MaxVolume.Float(), 0f, 1f);
                        var color = sol.GetColor(_prototype);
                        _appearance.SetData(dummy, SolutionContainerVisuals.SolutionName, solKey);
                        _appearance.SetData(dummy, SolutionContainerVisuals.FillFraction, fraction);
                        _appearance.SetData(dummy, SolutionContainerVisuals.Color, color);
                    }
                }

                if (EntMan.TryGetComponent<BloodPackComponent>(dummy, out var packComp) &&
                    _sprite.LayerMapTryGet((dummy, spriteComp), BloodPackVisuals.Fill, out var fillIdx, false))
                {
                    Solution? packSol = null;
                    foreach (var (key, candidate) in solMan.Solutions)
                    {
                        if (key == packComp.Solution)
                        {
                            packSol = candidate;
                            break;
                        }
                    }

                    if (packSol != null && packSol.MaxVolume > 0)
                    {
                        var pct = Math.Clamp(packSol.Volume.Float() / packSol.MaxVolume.Float(), 0f, 1f);
                        var level = Content.Shared.Rounding.ContentHelpers.RoundToNearestLevels(pct, 1f, packComp.MaxFillLevels);
                        if (level > 0)
                        {
                            _sprite.LayerSetRsiState((dummy, spriteComp), fillIdx, $"{packComp.FillBaseName}{level}");
                            _sprite.LayerSetVisible((dummy, spriteComp), fillIdx, true);
                            _sprite.LayerSetColor((dummy, spriteComp), fillIdx, packSol.GetColor(_prototype));
                        }
                        else
                        {
                            _sprite.LayerSetVisible((dummy, spriteComp), fillIdx, false);
                        }
                    }
                }
            }

            _appearance.OnChangeData(dummy, spriteComp);

            foreach (var layer in spriteComp.AllLayers)
            {
                if (!layer.Visible)
                    continue;

                Texture? tex = layer.Texture;
                if (tex == null && layer.RsiState.IsValid)
                {
                    var rsi = layer.Rsi ?? spriteComp.BaseRSI;
                    if (rsi != null && rsi.TryGetState(layer.RsiState, out var state))
                        tex = state.Frame0;
                }

                if (tex == null)
                    continue;

                iconContainer.AddChild(new TextureRect
                {
                    Texture = tex,
                    Stretch = TextureRect.StretchMode.KeepAspectCentered,
                    SetSize = new Vector2(32, 32),
                    ModulateSelfOverride = layer.Color * spriteComp.Color,
                });
            }
        }
        finally
        {
            EntMan.DeleteEntity(dummy);
        }
    }
    // Stories-VendorIconFix-End

    private bool IsSectionValid(CMVendorSection section)
    {
        if (_player.LocalEntity is { } localEntity && EntMan.HasComponent<BypassInteractionChecksComponent>(localEntity))
            return true;

        var validJob = true;
        var validRank = true;
        if (_player.LocalSession != null && _mind.TryGetMind(_player.LocalSession.UserId, out var mindId))
        {
            foreach (var job in section.Jobs)
            {
                if (!_job.MindHasJobWithId(mindId, job.Id))
                    validJob = false;
                else
                {
                    validJob = true;
                    break;
                }
            }

            if (_player.LocalEntity != null)
            {
                foreach (var rank in section.Ranks)
                {
                    var userRank = _rank.GetRank(_player.LocalEntity.Value);
                    if (userRank is null || userRank != rank)
                        validRank = false;
                    else
                    {
                        validRank = true;
                        break;
                    }
                }
            }
        }

        var validHoliday = section.Holidays.Count == 0;
        foreach (var holiday in section.Holidays)
        {
            if (_rmcHoliday.IsActiveHoliday(holiday))
                validHoliday = true;
        }

        return validJob && validHoliday && validRank;
    }

    private void OnButtonPressed(int sectionIndex, int entryIndex, List<int> linkedEntryIndexes)
    {
        var msg = new CMVendorVendBuiMsg(sectionIndex, entryIndex, linkedEntryIndexes);
        SendPredictedMessage(msg);
    }

    private void OnSearchChanged(LineEditEventArgs args)
    {
        ApplySearchFilter(args.Text);
    }

    private void ApplySearchFilter(string? text)
    {
        if (_window == null)
            return;

        foreach (var sectionControl in _window.Sections.Children)
        {
            if (sectionControl is not CMAutomatedVendorSection section)
                continue;

            var any = false;
            foreach (var entriesControl in section.Entries.Children)
            {
                if (entriesControl is not CMAutomatedVendorEntry entry)
                    continue;

                if (string.IsNullOrWhiteSpace(text))
                    entry.Visible = true;
                else
                    entry.Visible = entry.Panel.Button.Label.Text?.Contains(text, OrdinalIgnoreCase) ?? false;

                if (entry.Visible)
                    any = true;
            }

            section.Visible = any && (section.Section == null || IsSectionValid(section.Section));
        }
    }

    public void Refresh()
    {
        if (_window == null)
            return;

        if (!EntMan.TryGetComponent(Owner, out CMAutomatedVendorComponent? vendor))
            return;

        var anyEntryWithPoints = false;
        var user = EntMan.GetComponentOrNull<CMVendorUserComponent>(_player.LocalEntity);
        var userPoints = vendor.PointsType == null
            ? user?.Points ?? 0
            : user?.ExtraPoints?.GetValueOrDefault(vendor.PointsType) ?? 0;

        if (NeedsSectionRebuild(vendor))
            RebuildSections(vendor, user);

        for (var sectionIndex = 0; sectionIndex < vendor.Sections.Count; sectionIndex++)
        {
            var section = vendor.Sections[sectionIndex];
            var uiSection = (CMAutomatedVendorSection) _window.Sections.GetChild(sectionIndex);
            uiSection.Label.SetMessage(GetSectionName(user, section));

            var sectionDisabled = false;
            if (section.Choices is { } choices)
            {
                if (user?.Choices.GetValueOrDefault(choices.Id) >= choices.Amount ||
                    user == null && choices.Amount <= 0)
                {
                    sectionDisabled = true;
                }
            }

            var anyAmount = false;
            for (var entryIndex = 0; entryIndex < section.Entries.Count; entryIndex++)
            {
                var entry = section.Entries[entryIndex];
                var uiEntry = (CMAutomatedVendorEntry) uiSection.Entries.GetChild(entryIndex);
                var disabled = sectionDisabled || entry.Amount <= 0;
                if (section.TakeAll is { } takeAllId)
                {
                    var takeAll = user?.TakeAll;
                    if (takeAll != null && takeAll.Contains((takeAllId, entry.Id)))
                        disabled = true;
                }
                if (section.TakeOne is { } takeOneId)
                {
                    var takeOne = user?.TakeOne;
                    if (takeOne != null && takeOne.Contains(takeOneId))
                        disabled = true;
                }

                if (entry.Points != null)
                {
                    anyEntryWithPoints = true;
                    uiEntry.Amount.Text = $"{entry.Points}P";

                    if (user == null || userPoints < entry.Points)
                        disabled = true;
                }
                else
                {
                    var hasPartialStack = HasPartialStack(entry.Id, vendor.PartialProductStacks);
                    uiEntry.Amount.Text = hasPartialStack
                        ? $"{entry.Amount}*" // Display asterisk (*) for items with partial stacks
                        : entry.Amount.ToString();
                }

                uiEntry.Amount.Modulate = disabled ? Color.Red : Color.White;
                uiEntry.Panel.Button.Disabled = disabled;

                if (!string.IsNullOrWhiteSpace(uiEntry.Amount.Text))
                    anyAmount = true;
            }

            for (var entryIndex = 0; entryIndex < section.Entries.Count; entryIndex++)
            {
                var uiEntry = (CMAutomatedVendorEntry) uiSection.Entries.GetChild(entryIndex);
                uiEntry.Amount.Visible = anyAmount;
            }
        }

        ApplySearchFilter(_window.Search.Text);
        _window.PointsLabel.Text = anyEntryWithPoints
            ? Loc.GetString("rmc-automated-vendor-points", ("points", userPoints))
            : string.Empty;

        if (!EntMan.TryGetComponent(Owner, out CMSolutionRefillerComponent? refiller))
        {
            _window.ReagentsContainer.Visible = false;
            return;
        }

        _window.ReagentsContainer.Visible = true;

        var current = refiller.Current;
        var max = refiller.Max;
        _window.ReagentsBar.MinValue = 0;
        _window.ReagentsBar.MaxValue = max.Int();
        _window.ReagentsBar.SetAsRatio((refiller.Current / refiller.Max).Float());
        _window.ReagentsLabel.Text = Loc.GetString("rmc-automated-vendor-units", ("units", current.Int()));
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        switch (message)
        {
            case CMVendorRefreshBuiMsg:
                Refresh();
                break;
        }
    }

    private FormattedMessage GetSectionName(CMVendorUserComponent? user, CMVendorSection section)
    {
        var name = new FormattedMessage();
        name.PushTag(new MarkupNode("bold", new MarkupParameter(section.Name.ToUpperInvariant()), null));
        name.AddText(section.Name.ToUpperInvariant());

        if (section.TakeAll != null)
        {
            var takeAll = user?.TakeAll;
            foreach (var entry in section.Entries)
            {
                if (takeAll == null || !takeAll.Contains((section.TakeAll, entry.Id)))
                {
                    name.AddText(Loc.GetString("rmc-automated-vendor-take-all"));
                    break;
                }
            }
        }
        else if (section.TakeOne != null)
        {
            var takeOne = user?.TakeOne;
            if (takeOne == null || !takeOne.Contains(section.TakeOne))
                name.AddText(Loc.GetString("rmc-automated-vendor-take-one"));
        }
        else if (section.Choices is { } choices)
        {
            if (user == null)
            {
                name.AddText(Loc.GetString("rmc-automated-vendor-choose", ("amount", choices.Amount)));
            }
            else
            {
                var left = choices.Amount - user.Choices.GetValueOrDefault(choices.Id);
                if (left > 0)
                    name.AddText(Loc.GetString("rmc-automated-vendor-choose", ("amount", left)));
            }
        }

        name.Pop();
        return name;
    }

    private bool HasPartialStack(EntProtoId entryId, Dictionary<string, int> partialStacks)
    {
        if (!_prototype.TryIndex(entryId, out var entryProto))
            return false;

        if (!entryProto.TryGetComponent<StackComponent>("Stack", out var stackComp))
            return false;

        return partialStacks.TryGetValue(stackComp.StackTypeId, out var partialAmount) && partialAmount > 0;
    }
}
