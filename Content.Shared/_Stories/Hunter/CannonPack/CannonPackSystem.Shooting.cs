using Content.Shared._Stories.Hunter.CannonPack.Components;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;

namespace Content.Shared._Stories.Hunter.CannonPack;

public sealed partial class CannonPackSystem
{
    private void OnCannonAttemptShoot(Entity<DualPlasmaCannonComponent> ent, ref AttemptShootEvent args)
    {
        if (TryGetFiringPack(ent, args.User, out _))
            return;

        args.Cancelled = true;
        args.Message = Loc.GetString("st-cannonpack-not-deployed");
    }

    private void OnCannonTakeAmmo(Entity<DualPlasmaCannonComponent> ent, ref TakeAmmoEvent args)
    {
        if (args.User is not { } user || !TryGetFiringPack(ent, user, out var pack))
        {
            args.Reason = Loc.GetString("st-cannonpack-not-deployed");
            return;
        }

        if (args.Shots <= 0 || !TryComp<BasicEntityAmmoProviderComponent>(ent, out var ammoProvider))
            return;

        var cost = pack.Comp.ShotCost;
        if (cost <= 0 || pack.Comp.Charge < args.Shots * cost)
        {
            args.Reason = Loc.GetString("st-cannonpack-no-power");
            return;
        }

        if (!TryDrainPower(user, pack, args.Shots * cost))
            return;

        for (var i = 0; i < args.Shots; i++)
        {
            var projectile = SpawnAttachedTo(ammoProvider.Proto, args.Coordinates);
            args.Ammo.Add((projectile, _gunSystem.EnsureShootable(projectile)));
        }
    }

    private void OnCannonAmmoCount(Entity<DualPlasmaCannonComponent> ent, ref GetAmmoCountEvent args)
    {
        var packUid = GetEntity(ent.Comp.Pack);
        if (!TryComp<CannonPackComponent>(packUid, out var pack) || !pack.CannonsDeployed || pack.ShotCost <= 0)
            return;

        args.Capacity = (int) (pack.MaxCharge / pack.ShotCost);
        args.Count = (int) (pack.Charge / pack.ShotCost);
    }

    private bool TryGetFiringPack(Entity<DualPlasmaCannonComponent> cannon, EntityUid user,
        out Entity<CannonPackComponent> pack)
    {
        if (HasCannonPack(user, out var equipped)
            && equipped.Value.Owner == GetEntity(cannon.Comp.Pack)
            && equipped.Value.Comp.CannonsDeployed
            && _hands.IsHolding(user, cannon))
        {
            pack = equipped.Value;
            return true;
        }

        pack = default;
        return false;
    }
}
