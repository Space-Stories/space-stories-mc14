using Content.Shared._RMC14.Marines;
using Content.Shared._RMC14.Rules;
using Content.Shared._Stories.Hunter.CannonPack.Components;
using Content.Shared.Inventory.Events;
using Content.Shared.Rounding;

namespace Content.Shared._Stories.Hunter.CannonPack;

public sealed partial class CannonPackSystem
{
    private void InitializePower() { }

    private void UpdatePower(float frameTime)
    {
        if (_net.IsClient)
            return;

        var query = EntityQueryEnumerator<CannonPackComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var pack, out var xform))
        {
            var wearer = xform.ParentUid;
            if (!wearer.IsValid())
                continue;
            if (!_inventory.TryGetSlotEntity(wearer, "back", out var equipped) || equipped != uid)
                continue;

            if (pack.Charge < pack.MaxCharge)
            {
                var regenRate = pack.RegenRate;
                var mapUid = xform.MapUid;
                if (mapUid.HasValue && (HasComp<AlmayerComponent>(mapUid.Value) || HasComp<RMCPlanetComponent>(mapUid.Value)))
                    regenRate = pack.ReducedRegenRate;
                pack.Charge = MathF.Min(pack.MaxCharge, pack.Charge + regenRate * frameTime);
                Dirty(uid, pack);
            }
            SetPackPowerAlert(wearer, (uid, pack));
        }
    }

    private void OnPackEquippedPower(Entity<CannonPackComponent> ent, ref GotEquippedEvent args)
    {
        SetPackPowerAlert(args.Equipee, ent);
    }

    public bool TryDrainPower(EntityUid user, Entity<CannonPackComponent> pack, float? amount = null)
    {
        var cost = amount ?? 1f;
        if (pack.Comp.Charge < cost)
        {
            _popup.PopupClient(Loc.GetString("st-cannonpack-no-power"), user, user);
            return false;
        }
        if (!_net.IsClient)
        {
            pack.Comp.Charge -= cost;
            Dirty(pack.Owner, pack.Comp);
            var wearer = GetPackWearer(pack);
            if (wearer.IsValid())
                SetPackPowerAlert(wearer, pack);
        }
        return true;
    }

    public void SetPackPowerAlert(EntityUid wearer, Entity<CannonPackComponent> pack)
    {
        if (pack.Comp.MaxCharge <= 0)
        {
            _alerts.ClearAlert(wearer, pack.Comp.PackPowerAlert);
            return;
        }
        var severity = ContentHelpers.RoundToLevels(MathF.Max(0f, pack.Comp.Charge), pack.Comp.MaxCharge, 10);
        _alerts.ShowAlert(wearer, pack.Comp.PackPowerAlert, (short)severity);
    }
}
