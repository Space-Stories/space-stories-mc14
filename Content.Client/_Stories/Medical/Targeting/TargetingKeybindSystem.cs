using Content.Shared._RMC14.Input;
using Content.Shared._Stories.Medical.BodyZones;
using Content.Shared._Stories.Medical.Targeting;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Shared.Input.Binding;

namespace Content.Client._Stories.Medical.Targeting;

public sealed partial class TargetingKeybindSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;

    public override void Initialize()
    {
        base.Initialize();

        CommandBinds.Builder
            .Bind(CMKeyFunctions.STTargetHead, InputCmdHandler.FromDelegate(_ => CycleHead()))
            .Bind(CMKeyFunctions.STTargetEyes, InputCmdHandler.FromDelegate(_ => SelectZone(BodyZone.Eyes)))
            .Bind(CMKeyFunctions.STTargetMouth, InputCmdHandler.FromDelegate(_ => SelectZone(BodyZone.Mouth)))
            .Bind(CMKeyFunctions.STTargetChest, InputCmdHandler.FromDelegate(_ => SelectZone(BodyZone.Chest)))
            .Bind(CMKeyFunctions.STTargetGroin, InputCmdHandler.FromDelegate(_ => SelectZone(BodyZone.Groin)))
            .Bind(CMKeyFunctions.STTargetLeftArm, InputCmdHandler.FromDelegate(_ => ToggleZone(BodyZone.LeftArm, BodyZone.LeftHand)))
            .Bind(CMKeyFunctions.STTargetRightArm, InputCmdHandler.FromDelegate(_ => ToggleZone(BodyZone.RightArm, BodyZone.RightHand)))
            .Bind(CMKeyFunctions.STTargetLeftHand, InputCmdHandler.FromDelegate(_ => SelectZone(BodyZone.LeftHand)))
            .Bind(CMKeyFunctions.STTargetRightHand, InputCmdHandler.FromDelegate(_ => SelectZone(BodyZone.RightHand)))
            .Bind(CMKeyFunctions.STTargetLeftLeg, InputCmdHandler.FromDelegate(_ => ToggleZone(BodyZone.LeftLeg, BodyZone.LeftFoot)))
            .Bind(CMKeyFunctions.STTargetRightLeg, InputCmdHandler.FromDelegate(_ => ToggleZone(BodyZone.RightLeg, BodyZone.RightFoot)))
            .Bind(CMKeyFunctions.STTargetLeftFoot, InputCmdHandler.FromDelegate(_ => SelectZone(BodyZone.LeftFoot)))
            .Bind(CMKeyFunctions.STTargetRightFoot, InputCmdHandler.FromDelegate(_ => SelectZone(BodyZone.RightFoot)))
            .Register<TargetingKeybindSystem>();
    }

    public override void Shutdown()
    {
        base.Shutdown();
        CommandBinds.Unregister<TargetingKeybindSystem>();
    }

    private void CycleHead()
    {
        if (_player.LocalEntity is not { } local ||
            !TryComp<StoriesTargetingComponent>(local, out var targeting))
        {
            return;
        }

        var controller = _ui.GetUIController<TargetingDollUIController>();
        var current = controller.GetEffectiveZone(targeting.SelectedZone);
        var next = current switch
        {
            BodyZone.Head => BodyZone.Eyes,
            BodyZone.Eyes => BodyZone.Mouth,
            _ => BodyZone.Head,
        };
        controller.SelectZone(next);
    }

    private void ToggleZone(BodyZone primary, BodyZone secondary)
    {
        if (_player.LocalEntity is not { } local ||
            !TryComp<StoriesTargetingComponent>(local, out var targeting))
        {
            return;
        }

        var controller = _ui.GetUIController<TargetingDollUIController>();
        var current = controller.GetEffectiveZone(targeting.SelectedZone);
        var next = current == primary ? secondary : primary;
        controller.SelectZone(next);
    }

    private void SelectZone(BodyZone zone)
    {
        if (_player.LocalEntity is not { } local ||
            !HasComp<StoriesTargetingComponent>(local))
        {
            return;
        }

        _ui.GetUIController<TargetingDollUIController>().SelectZone(zone);
    }
}
