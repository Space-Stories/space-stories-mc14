using Content.Shared._RMC14.Dropship.Weapon;
using Content.Shared._RMC14.TacticalMap;

namespace Content.Client._RMC14.Dropship.Weapon;

public sealed class DropshipWeaponSystem : SharedDropshipWeaponSystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<DropshipTerminalWeaponsComponent, AfterAutoHandleStateEvent>(OnWeaponsState);
        // Stories-DropshipCameraRefresh-Start
        SubscribeLocalEvent<DropshipTargetComponent, AfterAutoHandleStateEvent>(OnTargetState);
        SubscribeLocalEvent<DropshipTargetEyeComponent, AfterAutoHandleStateEvent>(OnTargetEyeState);
        SubscribeLocalEvent<DropshipTargetEyeComponent, ComponentStartup>(OnTargetEyeStartup);
        // Stories-DropshipCameraRefresh-End
    }

    private void OnWeaponsState(Entity<DropshipTerminalWeaponsComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        RefreshWeaponsUI(ent);
    }

    // Stories-DropshipCameraRefresh-Start
    private void OnTargetState(Entity<DropshipTargetComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        RefreshTargetTerminals(ent.Comp);
    }

    private void OnTargetEyeState(Entity<DropshipTargetEyeComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (ent.Comp.Target is not { } target || !TryComp<DropshipTargetComponent>(target, out var targetComp))
            return;

        RefreshTargetTerminals(targetComp);
    }

    private void OnTargetEyeStartup(Entity<DropshipTargetEyeComponent> ent, ref ComponentStartup args)
    {
        if (ent.Comp.Target is not { } target || !TryComp<DropshipTargetComponent>(target, out var targetComp))
            return;

        RefreshTargetTerminals(targetComp);
    }

    private void RefreshTargetTerminals(DropshipTargetComponent target)
    {
        foreach (var terminalUid in target.Eyes.Keys)
        {
            if (TryComp<DropshipTerminalWeaponsComponent>(terminalUid, out var terminal))
                RefreshWeaponsUI((terminalUid, terminal));
        }
    }
    // Stories-DropshipCameraRefresh-End

    protected override void RefreshWeaponsUI(Entity<DropshipTerminalWeaponsComponent> terminal)
    {
        try
        {
            base.RefreshWeaponsUI(terminal);
            if (!TryComp(terminal, out UserInterfaceComponent? ui))
                return;

            foreach (var open in ui.ClientOpenInterfaces.Values)
            {
                if (open is DropshipWeaponsBui bui)
                    bui.Refresh();
            }
        }
        catch (Exception e)
        {
            Log.Error($"Error refreshing {nameof(DropshipWeaponsBui)}:\n{e}");
        }
    }
}
