using Content.Client.Stylesheets;
using Content.Shared._Stories.Medical.Bioprinter;
using JetBrains.Annotations;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;

namespace Content.Client._Stories.Medical.Bioprinter;

[UsedImplicitly]
public sealed partial class BioprinterBui(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [Dependency] private IPrototypeManager _prototypes = default!;

    private BioprinterWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<BioprinterWindow>();
        _window.MetalBar.ForegroundStyleBoxOverride = new StyleBoxFlat(Color.FromHex("#4972A1"));
        _window.EjectButton.OnPressed += _ => SendMessage(new BioprinterEjectMsg());
        Refresh();
    }

    public void Refresh()
    {
        if (_window == null || !EntMan.TryGetComponent<BioprinterComponent>(Owner, out var comp))
            return;

        _window.MetalLabel.Text = $"{comp.StoredMetal}/{comp.MaxMetal}";
        _window.MetalBar.MaxValue = comp.MaxMetal;
        _window.MetalBar.Value = comp.StoredMetal;
        _window.PrintingPanel.Visible = comp.Working;
        if (comp.Working)
        {
            var printingName = comp.PrintingProto is { } pp && _prototypes.TryIndex(pp, out var pProto)
                ? pProto.Name
                : comp.PrintingProto?.Id ?? "...";
            _window.StatusLabel.Text = Loc.GetString("st-bioprinter-status-working", ("name", printingName));
        }

        _window.EjectButton.Disabled = comp.StoredMetal < 100 || comp.Working;

        _window.RecipesContainer.RemoveAllChildren();
        for (var i = 0; i < comp.Recipes.Count; i++)
        {
            var recipe = comp.Recipes[i];
            var name = _prototypes.TryIndex(recipe, out var proto) ? proto.Name : recipe.Id;
            var rowBg = new PanelContainer
            {
                PanelOverride = new StyleBoxFlat
                {
                    BackgroundColor = i % 2 == 0 ? Color.FromHex("#FFFFFF0D") : Color.Transparent,
                    ContentMarginLeftOverride = 6,
                    ContentMarginRightOverride = 6,
                    ContentMarginTopOverride = 4,
                    ContentMarginBottomOverride = 4,
                },
            };
            var row = new BoxContainer
            {
                Orientation = BoxContainer.LayoutOrientation.Horizontal,
                SeparationOverride = 8,
            };
            row.AddChild(new Label
            {
                Text = name,
                HorizontalExpand = true,
                VerticalAlignment = Control.VAlignment.Center,
            });
            row.AddChild(new Label
            {
                Text = Loc.GetString("st-bioprinter-cost-info", ("metal", comp.MetalCost), ("time", (int) comp.PrintDuration.TotalSeconds)),
                Modulate = Color.FromHex("#AAAAAA"),
                VerticalAlignment = Control.VAlignment.Center,
            });
            var canPrint = !comp.Working && comp.StoredMetal >= comp.MetalCost;
            var btn = new Button
            {
                Text = Loc.GetString("st-bioprinter-print-action"),
                Disabled = !canPrint,
                MinWidth = 72,
            };
            if (canPrint)
                btn.AddStyleClass(StyleNano.StyleClassButtonColorGreen);
            var id = recipe.Id;
            btn.OnPressed += _ => SendMessage(new BioprinterPrintMsg(id));
            row.AddChild(btn);
            rowBg.AddChild(row);
            _window.RecipesContainer.AddChild(rowBg);
        }
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);
        Refresh();
    }
}
