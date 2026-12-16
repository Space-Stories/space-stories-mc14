using Content.Shared._RMC14.Armor;
using Content.Shared._Stories.Hunter.Bracer;
using Content.Shared._Stories.Hunter.Bracer.Components;
using Content.Shared.Actions;
using Content.Shared.Alert;
using Content.Shared.Examine;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;

namespace Content.Shared._Stories.Hunter.PowerArmor;

public sealed partial class PowerArmorSystem : EntitySystem
{
    [Dependency] private readonly SharedActionsSystem _actions = default!;
    [Dependency] private readonly AlertsSystem _alerts = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly BracerSystem _bracer = default!;
    [Dependency] private readonly InventorySystem _inventory = default!;
    [Dependency] private readonly INetManager _net = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PowerArmorComponent, GotUnequippedEvent>(OnGotUnequipped);
        SubscribeLocalEvent<PowerArmorComponent, GetItemActionsEvent>(OnGetItemActions);
        SubscribeLocalEvent<PowerArmorComponent, CMGetArmorEvent>(OnGetArmor);
        SubscribeLocalEvent<PowerArmorComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<PowerArmorComponent, TogglePowerArmorApBoostEvent>(OnToggleApBoost);
    }

    private void OnGotUnequipped(Entity<PowerArmorComponent> ent, ref GotUnequippedEvent args)
    {
        if (_net.IsServer && ent.Comp.ApBoostActive)
            DisableApBoost(args.Equipee, ent);
    }

    private void OnGetItemActions(Entity<PowerArmorComponent> ent, ref GetItemActionsEvent args)
    {
        if (args.InHands || !IsWearingArmor(args.User, ent))
            return;

        args.AddAction(ref ent.Comp.ToggleApBoostAction, ent.Comp.ToggleApBoostActionId);
        if (ent.Comp.ToggleApBoostAction is { } action)
            _actions.SetToggled(action, ent.Comp.ApBoostActive);

        Dirty(ent);
    }

    private void OnToggleApBoost(Entity<PowerArmorComponent> ent, ref TogglePowerArmorApBoostEvent args)
    {
        var user = args.Performer;
        if (_net.IsClient || args.Handled || !IsWearingArmor(user, ent))
            return;

        if (ent.Comp.ApBoostActive)
        {
            args.Handled = true;
            DisableApBoost(user, ent);
            _audio.PlayPvs(ent.Comp.ApBoostOffSound, user);
            _popup.PopupEntity(Loc.GetString("st-powerarmor-ap-boost-disabled"), user, user);
            return;
        }

        if (!TryGetBracer(user, out var bracer))
        {
            _popup.PopupEntity(Loc.GetString("st-powerarmor-ap-boost-disabled-no-bracer"), user, user);
            return;
        }

        if (!TryPayForBoost(user, bracer, ent.Comp))
            return;

        args.Handled = true;
        ent.Comp.ApBoostActive = true;
        Dirty(ent);

        if (ent.Comp.ToggleApBoostAction is { } action)
            _actions.SetToggled(action, true);

        _audio.PlayPvs(ent.Comp.ApBoostOnSound, user);
        _popup.PopupEntity(Loc.GetString("st-powerarmor-ap-boost-enabled"), user, user);
    }

    private void OnGetArmor(Entity<PowerArmorComponent> ent, ref CMGetArmorEvent args)
    {
        if (ent.Comp.ApBoostActive)
            args.Bullet += ent.Comp.ApBoostBulletArmor;
    }

    private void OnExamined(Entity<PowerArmorComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange && ent.Comp.ApBoostActive)
            args.PushMarkup(Loc.GetString("st-powerarmor-ap-boost-active", ("bulletBonus", ent.Comp.ApBoostBulletArmor)));
    }

    private bool IsWearingArmor(EntityUid wearer, EntityUid armor)
    {
        return _inventory.TryGetSlotEntity(wearer, "outerClothing", out var equipped) && equipped == armor;
    }

    private bool TryGetBracer(EntityUid user, out Entity<HunterBracerComponent> bracer)
    {
        if (_bracer.IsHunterWithBracer(user, out var equipped) && _bracer.IsAuthorized(user, equipped.Value.Comp))
        {
            bracer = equipped.Value;
            return true;
        }

        bracer = default;
        return false;
    }

    private bool TryPayForBoost(EntityUid user, Entity<HunterBracerComponent> bracer, PowerArmorComponent armor)
    {
        if (bracer.Comp.Charge < armor.ApBoostPowerCost)
        {
            _popup.PopupEntity(Loc.GetString("st-powerarmor-ap-boost-disabled-no-power"), user, user);
            return false;
        }

        if (!_bracer.TryDrainPower(user, bracer, armor.ApBoostPowerCost))
            return false;

        armor.ApBoostTickTimer = armor.ApBoostTickInterval;
        return true;
    }

    private void DisableApBoost(EntityUid wearer, Entity<PowerArmorComponent> armor)
    {
        armor.Comp.ApBoostActive = false;
        armor.Comp.ApBoostTickTimer = 0;
        Dirty(armor);

        if (armor.Comp.ToggleApBoostAction is { } action)
            _actions.SetToggled(action, false);

        _alerts.ClearAlert(wearer, armor.Comp.ApBoostAlert);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_net.IsClient)
            return;

        var query = EntityQueryEnumerator<PowerArmorComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var armor, out var xform))
        {
            if (!armor.ApBoostActive)
                continue;

            var wearer = xform.ParentUid;
            if (!wearer.IsValid() || !IsWearingArmor(wearer, uid))
            {
                DisableApBoost(wearer, (uid, armor));
                continue;
            }

            if (!TryGetBracer(wearer, out var bracer))
            {
                DisableApBoost(wearer, (uid, armor));
                _popup.PopupEntity(Loc.GetString("st-powerarmor-ap-boost-disabled-no-bracer"), wearer, wearer);
                continue;
            }

            armor.ApBoostTickTimer -= frameTime;
            if (armor.ApBoostTickTimer <= 0 && !TryPayForBoost(wearer, bracer, armor))
                DisableApBoost(wearer, (uid, armor));
        }
    }
}

public sealed partial class TogglePowerArmorApBoostEvent : InstantActionEvent
{
}
