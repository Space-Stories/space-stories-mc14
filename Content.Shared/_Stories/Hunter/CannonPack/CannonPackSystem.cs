using System.Diagnostics.CodeAnalysis;
using Content.Shared._RMC14.Stealth;
using Content.Shared._Stories.Hunter.Bracer;
using Content.Shared._Stories.Hunter.CannonPack.Components;
using Content.Shared.Actions;
using Content.Shared.Alert;
using Content.Shared.Body.Systems;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage;
using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Examine;
using Content.Shared.Interaction.Events;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Popups;
using Content.Shared.Stunnable;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Shared._Stories.Hunter.CannonPack;

public sealed partial class CannonPackSystem : EntitySystem
{
    [Dependency] private readonly SharedActionsSystem _actions = default!;
    [Dependency] private readonly AlertsSystem _alerts = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedBodySystem _body = default!;
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly SharedContainerSystem _container = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly SharedGunSystem _gunSystem = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly InventorySystem _inventory = default!;
    [Dependency] private readonly ItemSlotsSystem _itemSlots = default!;
    [Dependency] private readonly INetManager _net = default!;
    [Dependency] private readonly IPrototypeManager _prototype = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedStunSystem _stun = default!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();
        InitializePower();
        InitializeDeployRetract();
        InitializeShooting();

        SubscribeLocalEvent<CannonPackComponent, ToggleDualPlasmaCannonsEvent>(OnToggleDualPlasmaCannons);
        SubscribeLocalEvent<DualPlasmaCannonComponent, DroppedEvent>(OnCannonDropped);
        SubscribeLocalEvent<DualPlasmaCannonComponent, AttemptShootEvent>(OnCannonAttemptShoot);
        SubscribeLocalEvent<DualPlasmaCannonComponent, TakeAmmoEvent>(OnCannonTakeAmmo);
        SubscribeLocalEvent<CannonPackComponent, GetItemActionsEvent>(OnGetActions);
        SubscribeLocalEvent<CannonPackComponent, GotEquippedEvent>(OnPackEquipped);
        SubscribeLocalEvent<CannonPackComponent, GotUnequippedEvent>(OnPackUnequipped);
        SubscribeLocalEvent<CannonPackComponent, ExaminedEvent>(OnPackExamine);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        UpdatePower(frameTime);
    }

    public bool HasCannonPack(EntityUid uid, [NotNullWhen(true)] out Entity<CannonPackComponent>? pack)
    {
        pack = null;
        if (!_inventory.TryGetSlotEntity(uid, "back", out var equipped) || !equipped.HasValue)
            return false;
        if (!TryComp<CannonPackComponent>(equipped.Value, out var packComp))
            return false;
        pack = (equipped.Value, packComp);
        return true;
    }

    public EntityUid GetPackWearer(Entity<CannonPackComponent> pack)
    {
        return Transform(pack.Owner).ParentUid;
    }

    private void OnPackExamine(Entity<CannonPackComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        var charge = (int)ent.Comp.Charge;
        var maxCharge = (int)ent.Comp.MaxCharge;

        args.PushMarkup(Loc.GetString("st-cannonpack-examine-charge", ("charge", charge), ("maxCharge", maxCharge)));
    }

    private void PunishHumanUser(EntityUid user, Entity<CannonPackComponent> pack)
    {
        if (!_net.IsServer)
            return;

        _popup.PopupEntity(Loc.GetString("st-cannonpack-punishment-shock"), user, user, PopupType.MediumCaution);

        _audio.PlayPvs(new SoundPathSpecifier("/Audio/Effects/sparks2.ogg"), user);
        Spawn("EffectSparks", _transform.GetMapCoordinates(user));

        var damage = new DamageSpecifier();
        damage.DamageDict.Add("Shock", 10);
        _damageable.TryChangeDamage(user, damage, origin: pack.Owner);

        _stun.TryKnockdown(user, TimeSpan.FromSeconds(4), true);
        _stun.TryStun(user, TimeSpan.FromSeconds(4), true);
    }
}
