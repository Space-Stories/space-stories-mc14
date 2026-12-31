using Content.Shared._RMC14.Mortar;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._RMC14.Mortar;

[UsedImplicitly]
public sealed class MortarBui(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private MortarWindow? _window;

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<MortarWindow>();

        Refresh();

        static int Parse(FloatSpinBox spinBox)
        {
            return (int) spinBox.Value;
        }


        // Stories-Mortar-Azimuth-Fix-start

        static void SetSpinBox(FloatSpinBox spinBox, int min, int max, int value)
        {
            spinBox.Value = Math.Clamp(value, min, max);

            spinBox.OnValueChanged += args =>
            {
                var newValue = Math.Clamp(args.Value, min, max);
                spinBox.Value = newValue;
            };
        }

        // Stories-Mortar-Azimuth-Fix-End



        if (EntMan.TryGetComponent(Owner, out MortarComponent? mortar))
        {

            // Stories-Mortar-Azimuth-Fix-Start
            SetSpinBox(_window.TargetX, 0, 359, mortar.Target.X);
            SetSpinBox(_window.TargetY, mortar.MinTarget, mortar.MaxTarget, mortar.Target.Y);
            SetSpinBox(_window.DialX, -mortar.MaxDial, mortar.MaxDial, mortar.Dial.X);
            SetSpinBox(_window.DialY, -mortar.MaxDial, mortar.MaxDial, mortar.Dial.Y);
            // Stories-Mortar-Azimuth-Fix-End

            _window.SetTargetButton.OnPressed += _ =>
                SendPredictedMessage(new MortarTargetBuiMsg((Parse(_window.TargetX), Parse(_window.TargetY))));

            _window.SetOffsetButton.OnPressed += _ =>
                SendPredictedMessage(new MortarDialBuiMsg((Parse(_window.DialX), Parse(_window.DialY))));
        }

        _window.ViewCameraButton.OnPressed += _ => SendPredictedMessage(new MortarViewCamerasMsg());
    }

    public void Refresh()
    {
        if (_window is not { IsOpen: true })
            return;

        if (!EntMan.TryGetComponent(Owner, out MortarComponent? mortar))
            return;

        static void SetValue(FloatSpinBox? spinBox, int value)
        {
            if (spinBox != null)
                spinBox.Value = value;
        }

        SetValue(_window.TargetX, mortar.Target.X);
        SetValue(_window.TargetY, mortar.Target.Y);
        SetValue(_window.DialX, mortar.Dial.X);
        SetValue(_window.DialY, mortar.Dial.Y);
        _window.MaxDialLabel.Text = Loc.GetString("rmc-mortar-offset-max", ("max", mortar.MaxDial));
    }
}
