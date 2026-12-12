using Content.Shared._Stories.Hunter.Bracer;
using Content.Shared._Stories.Hunter.CannonPack.Components;
using Content.Shared.Alert;
using Content.Shared.Popups;
using Content.Shared.Rounding;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;

namespace Content.Shared._Stories.Hunter.CannonPack;

public sealed partial class CannonPackSystem
{
    private void InitializeShooting() { }

    private void OnCannonAttemptShoot(Entity<DualPlasmaCannonComponent> ent, ref AttemptShootEvent args)
    {
        var packUid = GetEntity(ent.Comp.Pack);
        if (!packUid.HasValue || !TryComp<CannonPackComponent>(packUid.Value, out var packComp))
        {
            args.Cancelled = true;
            return;
        }
        if (!packComp.CannonsDeployed)
        {
            args.Cancelled = true;
            _popup.PopupClient(Loc.GetString("st-cannonpack-not-deployed"), args.User, args.User, PopupType.SmallCaution);
            return;
        }
        var packXform = Transform(packUid.Value);
        var wearer = packXform.ParentUid;
        if (!wearer.IsValid() || wearer != args.User)
            args.Cancelled = true;
    }

    private void OnCannonTakeAmmo(Entity<DualPlasmaCannonComponent> ent, ref TakeAmmoEvent args)
    {
        var packUid = GetEntity(ent.Comp.Pack);
        if (!packUid.HasValue || args.User is not { } user)
            return;
        if (!TryComp<CannonPackComponent>(packUid.Value, out var packComp))
        {
            args.Reason = Loc.GetString("st-cannonpack-no-power");
            return;
        }
        if (!packComp.CannonsDeployed)
        {
            args.Reason = Loc.GetString("st-cannonpack-not-deployed");
            return;
        }
        var costPerShot = packComp.ShotCost;
        if (costPerShot <= 0)
            return;

        // Client-side: just check, don't drain or spawn
        if (_net.IsClient)
        {
            if (packComp.Charge < costPerShot)
                args.Reason = Loc.GetString("st-cannonpack-no-power");
            return;
        }

        // Server-side: check total energy needed for all cannons
        var totalShots = args.Shots;
        var totalCost = totalShots * costPerShot;
        if (packComp.Charge < totalCost)
        {
            args.Reason = Loc.GetString("st-cannonpack-no-power");
            return;
        }

        packComp.Charge -= totalCost;
        Dirty(packUid.Value, packComp);

        // Restore ammo count so the cannons can keep firing as long as there is pack energy
        if (TryComp<BasicEntityAmmoProviderComponent>(ent, out var ammoProvider))
        {
            ammoProvider.Count = ammoProvider.Capacity;
            Dirty(ent, ammoProvider);
        }

        // Update power alert for wearer
        var wearer = Transform(packUid.Value).ParentUid;
        if (wearer.IsValid())
        {
            var severity = ContentHelpers.RoundToLevels(MathF.Max(0f, packComp.Charge), packComp.MaxCharge, 10);
            _alerts.ShowAlert(wearer, packComp.PackPowerAlert, (short)severity);
        }
    }
}
