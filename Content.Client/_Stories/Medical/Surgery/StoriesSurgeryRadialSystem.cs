using Content.Client.Stylesheets;
using Content.Client.UserInterface.Controls;
using Content.Shared._Stories.Medical.BodyZones;
using Content.Shared._Stories.Medical.Surgery;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Utility;

namespace Content.Client._Stories.Medical.Surgery;

public sealed partial class StoriesSurgeryRadialSystem : EntitySystem
{
    private static readonly ResPath DefaultIcon = new("_RMC14/Objects/Medical/Surgery/scalpel.rsi");

    [Dependency] private IUserInterfaceManager _ui = default!;

    private SimpleRadialMenu? _activeMenu;
    private DefaultWindow? _confirmWindow;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<OpenSurgeryRadialEvent>(OnOpenRadial);
        SubscribeNetworkEvent<OpenOptableAnesthesiaConfirmEvent>(OnOpenOptableConfirm);
    }

    private void OnOpenOptableConfirm(OpenOptableAnesthesiaConfirmEvent ev)
    {
        _confirmWindow?.Close();

        var window = new DefaultWindow
        {
            Title = Loc.GetString("st-optable-confirm-title"),
            MinSize = new System.Numerics.Vector2(380, 140),
            SetWidth = 380,
        };

        var root = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            Margin = new Thickness(10, 8),
            SeparationOverride = 10,
        };

        var bodyLabel = new RichTextLabel
        {
            HorizontalExpand = true,
            Margin = new Thickness(4, 2),
        };
        bodyLabel.SetMessage(Loc.GetString("st-optable-confirm-body"));
        root.AddChild(bodyLabel);

        var buttons = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalAlignment = Control.HAlignment.Center,
            SeparationOverride = 16,
        };

        var yesButton = new Button
        {
            Text = Loc.GetString("st-surgery-amputate-confirm-yes"),
            MinWidth = 100,
            StyleClasses = { StyleNano.StyleClassButtonColorGreen },
        };
        yesButton.OnPressed += _ =>
        {
            RaiseNetworkEvent(new ConfirmOptableAnesthesiaEvent(ev.Table, true));
            window.Close();
        };

        var noButton = new Button
        {
            Text = Loc.GetString("st-surgery-amputate-confirm-no"),
            MinWidth = 100,
            StyleClasses = { StyleNano.StyleClassButtonColorRed },
        };
        noButton.OnPressed += _ =>
        {
            RaiseNetworkEvent(new ConfirmOptableAnesthesiaEvent(ev.Table, false));
            window.Close();
        };

        buttons.AddChild(yesButton);
        buttons.AddChild(noButton);
        root.AddChild(buttons);
        window.Contents.AddChild(root);

        window.OpenCentered();
        _confirmWindow = window;
    }

    private void OnOpenRadial(OpenSurgeryRadialEvent ev)
    {
        _activeMenu?.Close();

        if (ev.Options.Count == 1 && ev.Options[0].StepId is SurgeryStepId.AmputateLimb or SurgeryStepId.CutMuscle)
        {
            OpenAmputationConfirm(ev.Target, ev.Tool, ev.Zone, ev.Options[0].StepId);
            return;
        }

        var menu = _ui.CreateWindow<SimpleRadialMenu>();
        var options = new List<RadialMenuOption>(ev.Options.Count);

        foreach (var opt in ev.Options)
        {
            options.Add(new RadialMenuActionOption<SurgeryStepId>(
                stepId =>
                {
                    menu.Close();
                    if (stepId is SurgeryStepId.AmputateLimb or SurgeryStepId.CutMuscle)
                    {
                        OpenAmputationConfirm(ev.Target, ev.Tool, ev.Zone, stepId);
                        return;
                    }

                    RaisePredictiveEvent(new SelectSurgeryStepEvent(ev.Target, ev.Tool, ev.Zone, stepId));
                },
                opt.StepId)
            {
                Sprite = new SpriteSpecifier.Rsi(DefaultIcon, "scalpel"),
                ToolTip = $"{opt.Name}: {opt.Description}",
            });
        }

        menu.SetButtons(options);
        menu.OpenOverMouseScreenPosition();
        _activeMenu = menu;
    }

    private void OpenAmputationConfirm(NetEntity target, NetEntity tool, BodyZone zone, SurgeryStepId stepId)
    {
        _confirmWindow?.Close();

        var zoneName = Loc.GetString($"st-zone-{zone.ToString().ToLowerInvariant()}");
        var window = new DefaultWindow
        {
            Title = Loc.GetString("st-surgery-amputate-confirm-title"),
            MinSize = new System.Numerics.Vector2(300, 120),
        };

        var root = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            Margin = new Thickness(10, 8),
            SeparationOverride = 10,
        };

        root.AddChild(new Label
        {
            Text = Loc.GetString("st-surgery-amputate-confirm-body", ("zone", zoneName)),
            HorizontalAlignment = Control.HAlignment.Center,
        });

        var buttons = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalAlignment = Control.HAlignment.Center,
            SeparationOverride = 16,
        };

        var yesButton = new Button
        {
            Text = Loc.GetString("st-surgery-amputate-confirm-yes"),
            MinWidth = 100,
            StyleClasses = { StyleNano.StyleClassButtonColorGreen },
        };
        yesButton.OnPressed += _ =>
        {
            RaisePredictiveEvent(new SelectSurgeryStepEvent(target, tool, zone, stepId));
            window.Close();
        };

        var noButton = new Button
        {
            Text = Loc.GetString("st-surgery-amputate-confirm-no"),
            MinWidth = 100,
            StyleClasses = { StyleNano.StyleClassButtonColorRed },
        };
        noButton.OnPressed += _ => window.Close();

        buttons.AddChild(yesButton);
        buttons.AddChild(noButton);
        root.AddChild(buttons);
        window.Contents.AddChild(root);

        window.OpenCentered();
        _confirmWindow = window;
    }
}
