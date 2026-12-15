using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Shared._Stories.Hunter.Bracer;
using Content.Shared._Stories.Hunter.CannonPack.Components;
using Content.Shared.Actions;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Hands.Components;
using Content.Shared.Interaction.Components;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory.Events;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Shared._Stories.Hunter.CannonPack;

public sealed partial class CannonPackSystem
{
    private void InitializeDeployRetract() { }

    private void OnToggleDualPlasmaCannons(Entity<CannonPackComponent> ent, ref ToggleDualPlasmaCannonsEvent args)
    {
        if (args.Handled)
            return;
        var user = args.Performer;
        if (!HasCannonPack(user, out var pack) || pack.Value.Owner != ent.Owner)
            return;
        if (_net.IsClient)
            return;
        args.Handled = true;
        if (pack.Value.Comp.CannonsDeployed)
            RetractDualPlasmaCannons(user, ent);
        else
            DeployDualPlasmaCannons(user, ent);
    }

    private void DeployDualPlasmaCannons(EntityUid user, Entity<CannonPackComponent> pack)
    {
        var packUid = pack.Owner;
        var packComp = pack.Comp;
        if (packComp.CannonsDeployed)
        {
            _popup.PopupEntity(Loc.GetString("st-cannonpack-already-deployed"), user, user);
            return;
        }
        if (_net.IsServer && HasComp<ActorComponent>(user))
        {
            if (CompOrNull<MetaDataComponent>(user)?.EntityPrototype?.ID != "STMobHunter")
            {
                PunishHumanUser(user, pack);
                return;
            }
        }
        if (!TryDrainPower(user, pack, packComp.DeployCost))
            return;
        if (!_itemSlots.TryGetSlot(packUid, CannonPackComponent.CannonSlotId, out var itemSlot)
            || itemSlot.Item is not { } cannonUid)
        {
            _popup.PopupEntity(Loc.GetString("st-cannonpack-deploy-fail"), user, user);
            return;
        }
        var handsComp = EnsureComp<HandsComponent>(user);
        var leftHandId = handsComp.Hands.Keys.FirstOrDefault(k => k.ToLower().Contains("left"));
        var rightHandId = handsComp.Hands.Keys.FirstOrDefault(k => k.ToLower().Contains("right"));
        if (leftHandId == null || rightHandId == null)
        {
            _popup.PopupEntity(Loc.GetString("st-cannonpack-no-free-hands"), user, user);
            return;
        }
        if (_hands.TryGetHeldItem(user, leftHandId, out var leftHeld) && leftHeld.HasValue)
        {
            _popup.PopupEntity(Loc.GetString("st-cannonpack-no-free-hands"), user, user);
            return;
        }
        if (_hands.TryGetHeldItem(user, rightHandId, out var rightHeld) && rightHeld.HasValue)
        {
            _popup.PopupEntity(Loc.GetString("st-cannonpack-no-free-hands"), user, user);
            return;
        }
        var wasLocked = itemSlot.Locked;
        _itemSlots.SetLock(packUid, itemSlot, false);
        EntityUid? leftCannon = null;
        EntityUid? rightCannon = null;
        try
        {
            if (!_itemSlots.TryEject(packUid, itemSlot, user, out var ejectedItem, true))
                return;
            if (leftHandId != null && _hands.TryPickup(user, ejectedItem.Value, leftHandId, false, animate: false))
            {
                var cannonComp = EnsureComp<DualPlasmaCannonComponent>(ejectedItem.Value);
                cannonComp.Pack = GetNetEntity(packUid);
                cannonComp.IsLeft = true;
                Dirty(ejectedItem.Value, cannonComp);
                EnsureComp<UnremoveableComponent>(ejectedItem.Value);
                leftCannon = ejectedItem.Value;
            }
            if (rightHandId != null && leftCannon.HasValue)
            {
                rightCannon = CloneCannon(user, leftCannon.Value, packUid);
                if (rightCannon.HasValue)
                    _hands.TryPickup(user, rightCannon.Value, rightHandId, false, animate: false);
            }
            if (leftCannon.HasValue)
            {
                packComp.CannonsDeployed = true;
                Dirty(packUid, packComp);
                _audio.PlayPvs(packComp.DeploySound, user);
                _popup.PopupEntity(Loc.GetString("st-cannonpack-deployed"), user, user);
                if (packComp.ToggleDualPlasmaCannonsAction.HasValue)
                    _actions.SetToggled(packComp.ToggleDualPlasmaCannonsAction.Value, true);
            }
            else
            {
                if (ejectedItem.HasValue && _itemSlots.TryInsert(packUid, itemSlot, ejectedItem.Value, null, true))
                    RemComp<UnremoveableComponent>(ejectedItem.Value);
            }
        }
        finally
        {
            _itemSlots.SetLock(packUid, itemSlot, wasLocked);
        }
    }

    private EntityUid? CloneCannon(EntityUid user, EntityUid sourceCannon, EntityUid packUid)
    {
        var meta = EnsureComp<MetaDataComponent>(sourceCannon);
        if (meta.EntityPrototype is null)
            return null;
        var prototype = meta.EntityPrototype.ID;
        var cloned = Spawn(prototype, Transform(sourceCannon).Coordinates);
        var cannonComp = EnsureComp<DualPlasmaCannonComponent>(cloned);
        cannonComp.Pack = GetNetEntity(packUid);
        cannonComp.IsLeft = false;
        Dirty(cloned, cannonComp);
        EnsureComp<UnremoveableComponent>(cloned);
        return cloned;
    }

    private void RetractDualPlasmaCannons(EntityUid user, Entity<CannonPackComponent> pack)
    {
        var packUid = pack.Owner;
        var packComp = pack.Comp;
        if (!packComp.CannonsDeployed)
        {
            _popup.PopupEntity(Loc.GetString("st-cannonpack-not-deployed"), user, user);
            return;
        }
        var cannonsToRetract = new List<EntityUid>();
        foreach (var held in _hands.EnumerateHeld(user))
        {
            if (!TerminatingOrDeleted(held) && TryComp<DualPlasmaCannonComponent>(held, out var cannonComp)
                && GetEntity(cannonComp.Pack) == packUid)
            {
                cannonsToRetract.Add(held);
            }
        }
        if (cannonsToRetract.Count == 0)
            return;
        if (!_itemSlots.TryGetSlot(packUid, CannonPackComponent.CannonSlotId, out var itemSlot))
            return;
        var firstCannon = cannonsToRetract[0];
        RemComp<UnremoveableComponent>(firstCannon);
        var wasLocked = itemSlot.Locked;
        _itemSlots.SetLock(packUid, itemSlot, false);
        try
        {
            if (_itemSlots.TryInsert(packUid, itemSlot, firstCannon, user, true))
            {
                var cannonComp = Comp<DualPlasmaCannonComponent>(firstCannon);
                cannonComp.Pack = null;
                cannonComp.IsLeft = false;
                Dirty(firstCannon, cannonComp);
                foreach (var cannon in cannonsToRetract.Skip(1))
                    QueueDel(cannon);
                packComp.CannonsDeployed = false;
                Dirty(packUid, packComp);
                _audio.PlayPvs(packComp.RetractSound, user);
                _popup.PopupEntity(Loc.GetString("st-cannonpack-retracted"), user, user);
                if (packComp.ToggleDualPlasmaCannonsAction.HasValue)
                    _actions.SetToggled(packComp.ToggleDualPlasmaCannonsAction.Value, false);
            }
            else
            {
                foreach (var cannon in cannonsToRetract)
                {
                    if (!TerminatingOrDeleted(cannon))
                        EnsureComp<UnremoveableComponent>(cannon);
                }
            }
        }
        finally
        {
            _itemSlots.SetLock(packUid, itemSlot, wasLocked);
        }
    }

    private void OnCannonDropped(Entity<DualPlasmaCannonComponent> ent, ref DroppedEvent args)
    {
        var packUid = GetEntity(ent.Comp.Pack);
        if (!packUid.HasValue || TerminatingOrDeleted(packUid.Value))
            return;
        if (!TryComp<CannonPackComponent>(packUid.Value, out var packComp))
            return;
        if (packComp.CannonsDeployed)
        {
            packComp.CannonsDeployed = false;
            Dirty(packUid.Value, packComp);
            if (packComp.ToggleDualPlasmaCannonsAction.HasValue)
                _actions.SetToggled(packComp.ToggleDualPlasmaCannonsAction.Value, false);
        }
    }

    private void OnGetActions(Entity<CannonPackComponent> ent, ref GetItemActionsEvent args)
    {
        if (args.InHands)
            return;
        args.AddAction(ref ent.Comp.ToggleDualPlasmaCannonsAction, ent.Comp.ToggleDualPlasmaCannonsActionId);
        if (ent.Comp.ToggleDualPlasmaCannonsAction.HasValue)
            _actions.SetToggled(ent.Comp.ToggleDualPlasmaCannonsAction.Value, ent.Comp.CannonsDeployed);
        Dirty(ent);
    }

    private void OnPackEquipped(Entity<CannonPackComponent> ent, ref GotEquippedEvent args)
    {
        if (args.Slot == "back")
            if (ent.Comp.ToggleDualPlasmaCannonsAction.HasValue)
                _actions.SetToggled(ent.Comp.ToggleDualPlasmaCannonsAction.Value, ent.Comp.CannonsDeployed);
    }

    private void OnPackUnequipped(Entity<CannonPackComponent> ent, ref GotUnequippedEvent args)
    {
        var wearer = args.Equipee;
        if (_net.IsClient || args.Slot != "back" || TerminatingOrDeleted(wearer))
            return;

        if (TerminatingOrDeleted(ent))
        {
            foreach (var held in _hands.EnumerateHeld(wearer))
            {
                if (!TerminatingOrDeleted(held) && TryComp<DualPlasmaCannonComponent>(held, out var cannon)
                    && GetEntity(cannon.Pack) == ent.Owner)
                    QueueDel(held);
            }
        }
        else if (ent.Comp.CannonsDeployed)
        {
            RetractDualPlasmaCannons(wearer, ent);
        }

        _alerts.ClearAlert(wearer, ent.Comp.PackPowerAlert);
    }
}
