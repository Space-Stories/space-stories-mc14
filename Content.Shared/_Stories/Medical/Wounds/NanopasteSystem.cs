using Content.Shared._Stories.Medical.BodyZones;
using Content.Shared._Stories.Medical.Damage;
using Content.Shared._Stories.Medical.Targeting;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Robust.Shared.Audio.Systems;
using Robust.Shared.GameStates;
using Robust.Shared.Network;

namespace Content.Shared._Stories.Medical.Wounds;

[RegisterComponent, NetworkedComponent]
public sealed partial class NanopasteComponent : Component
{
    [DataField]
    public float HealAmount = 15f;
}

public sealed partial class NanopasteSystem : EntitySystem
{
    private const string OintmentSound = "/Audio/_RMC14/Medical/ointment.ogg";

    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private LocalizedBodySystem _localizedBody = default!;
    [Dependency] private LocalizedDamageSystem _localizedDamage = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStackSystem _stacks = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<NanopasteComponent, UseInHandEvent>(OnUseInHand);
        SubscribeLocalEvent<NanopasteComponent, AfterInteractEvent>(OnAfterInteract);
    }

    private void OnUseInHand(Entity<NanopasteComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        if (TryApply(args.User, args.User, ent))
            args.Handled = true;
    }

    private void OnAfterInteract(Entity<NanopasteComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (TryApply(args.User, target, ent))
            args.Handled = true;
    }

    private bool TryApply(EntityUid user, EntityUid target, Entity<NanopasteComponent> paste)
    {
        var zone = TryComp<StoriesTargetingComponent>(user, out var targeting)
            ? targeting.SelectedZone
            : BodyZone.Chest;

        if (!_localizedBody.TryGetLimb(target, zone, out var limb))
            return false;

        if ((limb.Comp.Status & (LimbStatusFlags.Robot | LimbStatusFlags.Synthskin)) == 0)
        {
            _popup.PopupClient(Loc.GetString("st-nanopaste-not-robot"), user, user);
            return false;
        }

        if (limb.Comp.Brute <= FixedPoint2.Zero && limb.Comp.Burn <= FixedPoint2.Zero)
        {
            _popup.PopupClient(Loc.GetString("st-nanopaste-no-damage"), user, user);
            return false;
        }

        if (!_net.IsServer)
            return true;

        if (!_stacks.Use(paste.Owner, 1))
            return false;

        limb.Comp.Brute = FixedPoint2.Max(FixedPoint2.Zero, limb.Comp.Brute - paste.Comp.HealAmount);
        limb.Comp.Burn = FixedPoint2.Max(FixedPoint2.Zero, limb.Comp.Burn - paste.Comp.HealAmount);
        Dirty(limb);

        if (TryComp<LocalizedBodyComponent>(target, out var bodyComp) &&
            TryComp<DamageableComponent>(target, out var damageable))
        {
            _localizedDamage.SyncMobDamage((target, bodyComp), damageable);
        }

        _audio.PlayPvs(OintmentSound, target);
        _popup.PopupEntity(Loc.GetString("st-nanopaste-applied"), target, user, PopupType.Medium);
        return true;
    }
}
