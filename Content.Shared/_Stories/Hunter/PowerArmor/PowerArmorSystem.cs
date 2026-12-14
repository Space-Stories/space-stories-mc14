using Content.Shared._RMC14.Armor;
using Content.Shared._Stories.Hunter.Bracer;
using Content.Shared._Stories.Hunter.Bracer.Components;
using Content.Shared.Actions;
using Content.Shared.Alert;
using Content.Shared.Examine;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Popups;
using Robust.Shared.Network;
using Robust.Shared.Audio.Systems;

namespace Content.Shared._Stories.Hunter.PowerArmor;

public sealed partial class PowerArmorSystem : EntitySystem
{
    [Dependency] private readonly InventorySystem _inventory = default!;
    [Dependency] private readonly SharedActionsSystem _actions = default!;
    [Dependency] private readonly AlertsSystem _alerts = default!;
    [Dependency] private readonly INetManager _net = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PowerArmorComponent, GotEquippedEvent>(OnGotEquipped);
        SubscribeLocalEvent<PowerArmorComponent, GotUnequippedEvent>(OnGotUnequipped);
        SubscribeLocalEvent<PowerArmorComponent, GetItemActionsEvent>(OnGetItemActions);
        SubscribeLocalEvent<PowerArmorComponent, CMGetArmorEvent>(OnGetArmor);
        SubscribeLocalEvent<PowerArmorComponent, ExaminedEvent>(OnExamined);

        var evtType = typeof(TogglePowerArmorApBoostEvent);
        SubscribeLocalEvent<PowerArmorComponent, TogglePowerArmorApBoostEvent>(OnToggleApBoost);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_net.IsClient)
            return;

        var query = EntityQueryEnumerator<PowerArmorComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var xform))
        {
            var wearer = xform.ParentUid;
            if (!wearer.IsValid())
                continue;

            // Check if bracer is equipped on the wearer
            if (!_inventory.TryGetSlotEntity(wearer, "gloves", out var bracerEntity) || !bracerEntity.HasValue)
            {
                // No bracer - disable AP boost if active
                if (comp.ApBoostActive)
                    DisableApBoost(wearer, uid, comp, "st-powerarmor-ap-boost-disabled-no-bracer");
                continue;
            }

            // Drain power from bracer while AP boost is active
            if (comp.ApBoostActive)
            {
                comp.ApBoostTickTimer -= frameTime;
                if (comp.ApBoostTickTimer <= 0)
                {
                    comp.ApBoostTickTimer = comp.ApBoostTickInterval;

                    if (!TryComp<HunterBracerComponent>(bracerEntity.Value, out var bracer))
                    {
                        DisableApBoost(wearer, uid, comp, "st-powerarmor-ap-boost-disabled-no-bracer");
                        continue;
                    }

                    bracer.Charge -= comp.ApBoostPowerCost;
                    Dirty(bracerEntity.Value, bracer);

                    if (bracer.Charge <= 0)
                    {
                        bracer.Charge = 0;
                        DisableApBoost(wearer, uid, comp, "st-powerarmor-ap-boost-disabled-no-power");
                    }
                }
            }
        }
    }

    private void DisableApBoost(EntityUid wearer, EntityUid armorUid, PowerArmorComponent comp, string reasonLocKey)
    {
        comp.ApBoostActive = false;
        Dirty(armorUid, comp);
        if (comp.ToggleApBoostAction.HasValue)
            _actions.SetToggled(comp.ToggleApBoostAction.Value, false);
        _alerts.ClearAlert(wearer, comp.ApBoostAlert);
        _popup.PopupClient(Loc.GetString(reasonLocKey), wearer, wearer);
    }

    private void OnGotEquipped(Entity<PowerArmorComponent> ent, ref GotEquippedEvent args)
    {
        // Power armor only works with bracer equipped - check immediately
        if (!_inventory.TryGetSlotEntity(args.Equipee, "gloves", out var bracerEntity) || !bracerEntity.HasValue)
        {
            // No bracer - ensure boost is off
            if (ent.Comp.ApBoostActive)
                DisableApBoost(args.Equipee, ent, ent.Comp, "st-powerarmor-ap-boost-disabled-no-bracer");
            return;
        }

        if (!TryComp<HunterBracerComponent>(bracerEntity.Value, out _))
        {
            if (ent.Comp.ApBoostActive)
                DisableApBoost(args.Equipee, ent, ent.Comp, "st-powerarmor-ap-boost-disabled-no-bracer");
        }
    }

    private void OnGotUnequipped(Entity<PowerArmorComponent> ent, ref GotUnequippedEvent args)
    {
        // Nothing to clean up since the armor is being removed
    }

    private void OnGetItemActions(Entity<PowerArmorComponent> ent, ref GetItemActionsEvent args)
    {
        if (args.InHands)
            return;

        var wearer = Transform(ent).ParentUid;
        if (!wearer.IsValid())
            return;

        // Only show action if bracer is equipped
        var hasBracer = _inventory.TryGetSlotEntity(wearer, "gloves", out var bracerEntity)
                        && bracerEntity.HasValue
                        && TryComp<HunterBracerComponent>(bracerEntity.Value, out _);

        args.AddAction(ref ent.Comp.ToggleApBoostAction, ent.Comp.ToggleApBoostActionId);

        if (ent.Comp.ToggleApBoostAction.HasValue)
        {
            _actions.SetToggled(ent.Comp.ToggleApBoostAction.Value, ent.Comp.ApBoostActive);
            _actions.SetEnabled(ent.Comp.ToggleApBoostAction.Value, hasBracer);
        }

        Dirty(ent);
    }

    private void OnToggleApBoost(Entity<PowerArmorComponent> ent, ref TogglePowerArmorApBoostEvent args)
    {
        if (args.Handled)
            return;

        var user = args.Performer;

        // Check if bracer is equipped
        if (!_inventory.TryGetSlotEntity(user, "gloves", out var bracerEntity) || !bracerEntity.HasValue)
        {
            return;
        }

        if (!TryComp<HunterBracerComponent>(bracerEntity.Value, out var bracer))
        {
            return;
        }

        if (_net.IsClient)
            return;

        args.Handled = true;
        ent.Comp.ApBoostActive = !ent.Comp.ApBoostActive;
        Dirty(ent);

        if (ent.Comp.ApBoostActive)
        {
            // Start the tick timer
            ent.Comp.ApBoostTickTimer = ent.Comp.ApBoostTickInterval;

            // Play sound
            _audio.PlayPvs(ent.Comp.ApBoostOnSound, user);

            // Popup notification
            _popup.PopupClient(Loc.GetString("st-powerarmor-ap-boost-enabled"), user, user);

            if (ent.Comp.ToggleApBoostAction.HasValue)
                _actions.SetToggled(ent.Comp.ToggleApBoostAction.Value, true);
        }
        else
        {
            // Reset the tick timer
            ent.Comp.ApBoostTickTimer = 0;

            // Play sound
            _audio.PlayPvs(ent.Comp.ApBoostOffSound, user);

            // Popup notification
            _popup.PopupClient(Loc.GetString("st-powerarmor-ap-boost-disabled"), user, user);

            if (ent.Comp.ToggleApBoostAction.HasValue)
                _actions.SetToggled(ent.Comp.ToggleApBoostAction.Value, false);
        }
    }

    private void OnGetArmor(Entity<PowerArmorComponent> ent, ref CMGetArmorEvent args)
    {
        if (ent.Comp.ApBoostActive)
        {
            args.Bullet += ent.Comp.ApBoostBulletArmor;
        }
    }

    private void OnExamined(Entity<PowerArmorComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        if (ent.Comp.ApBoostActive)
        {
            args.PushMarkup(Loc.GetString(
                "st-powerarmor-ap-boost-active",
                ("bulletBonus", ent.Comp.ApBoostBulletArmor)
            ));
        }
    }
}

/// <summary>
/// Event raised when the player toggles the armor-piercing boost on their power armor.
/// </summary>
public sealed partial class TogglePowerArmorApBoostEvent : InstantActionEvent
{
}
