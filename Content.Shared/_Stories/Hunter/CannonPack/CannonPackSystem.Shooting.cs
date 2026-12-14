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

        // Check total energy needed for all cannons
        var totalShots = args.Shots;
        var totalCost = totalShots * costPerShot;
        if (packComp.Charge < totalCost)
        {
            args.Reason = Loc.GetString("st-cannonpack-no-power");
            return;
        }

        // Drain charge only on server (client prediction doesn't drain)
        if (_net.IsServer)
        {
            packComp.Charge -= totalCost;
            Dirty(packUid.Value, packComp);
        }

        // Spawn projectile manually (OnBasicEntityTakeAmmo skips dual plasma cannons)
        // Both client and server spawn for prediction consistency
        var ammoProvider = Comp<BasicEntityAmmoProviderComponent>(ent);
        for (var i = 0; i < args.Shots; i++)
        {
            var projectile = SpawnAttachedTo(ammoProvider.Proto, args.Coordinates);
            args.Ammo.Add((projectile, _gunSystem.EnsureShootable(projectile)));
        }
        ammoProvider.Count--;
        _appearance.SetData(ent.Owner, AmmoVisuals.HasAmmo, ammoProvider.Count != 0);
        _appearance.SetData(ent.Owner, AmmoVisuals.AmmoCount, ammoProvider.Count ?? 0);
        _appearance.SetData(ent.Owner, AmmoVisuals.AmmoMax, ammoProvider.Capacity ?? 0);
        Dirty(ent, ammoProvider);

        // Update power alert for wearer
        var wearer = Transform(packUid.Value).ParentUid;
        if (wearer.IsValid())
        {
            var severity = ContentHelpers.RoundToLevels(MathF.Max(0f, packComp.Charge), packComp.MaxCharge, 10);
            _alerts.ShowAlert(wearer, packComp.PackPowerAlert, (short)severity);
        }
    }
}
