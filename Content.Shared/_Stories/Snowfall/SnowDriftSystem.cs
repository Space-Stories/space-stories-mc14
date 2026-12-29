using Content.Shared._RMC14.Atmos;
using Content.Shared._RMC14.Xenonids;
using Content.Shared._RMC14.Xenonids.Charge;
using Content.Shared.ActionBlocker;
using Content.Shared.Burial.Components;
using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Item.ItemToggle.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;

namespace Content.Shared._Stories.Snowfall;

public sealed partial class SnowDriftSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private readonly HashSet<EntityUid> _toUpdate = new();
    private readonly HashSet<EntityUid> _intersecting = new();

    private EntityQuery<ActiveXenoToggleChargingComponent> _activeToggleChargingQuery;
    private EntityQuery<AffectedBySnowComponent> _affectedQuery;
    private EntityQuery<RMCIgniteOnCollideComponent> _igniteQuery;
    private EntityQuery<ItemToggleComponent> _itemToggleQuery;
    private EntityQuery<MovementSpeedModifierComponent> _movementQuery;
    private EntityQuery<PhysicsComponent> _physicsQuery;
    private EntityQuery<ShovelComponent> _shovelQuery;
    private EntityQuery<SnowDriftComponent> _snowQuery;
    private EntityQuery<TileFireComponent> _tileFireQuery;
    private EntityQuery<XenoChargingComponent> _xenoChargingQuery;
    private EntityQuery<XenoComponent> _xenoQuery;

    public override void Initialize()
    {
        base.Initialize();

        UpdatesAfter.Add(typeof(SharedPhysicsSystem));

        _activeToggleChargingQuery = GetEntityQuery<ActiveXenoToggleChargingComponent>();
        _affectedQuery = GetEntityQuery<AffectedBySnowComponent>();
        _igniteQuery = GetEntityQuery<RMCIgniteOnCollideComponent>();
        _itemToggleQuery = GetEntityQuery<ItemToggleComponent>();
        _movementQuery = GetEntityQuery<MovementSpeedModifierComponent>();
        _physicsQuery = GetEntityQuery<PhysicsComponent>();
        _shovelQuery = GetEntityQuery<ShovelComponent>();
        _snowQuery = GetEntityQuery<SnowDriftComponent>();
        _tileFireQuery = GetEntityQuery<TileFireComponent>();
        _xenoChargingQuery = GetEntityQuery<XenoChargingComponent>();
        _xenoQuery = GetEntityQuery<XenoComponent>();

        SubscribeLocalEvent<SnowDriftComponent, AnchorStateChangedEvent>(OnSnowAnchorChanged);
        SubscribeLocalEvent<SnowDriftComponent, ComponentShutdown>(OnSnowShutdown);
        SubscribeLocalEvent<SnowDriftComponent, MapInitEvent>(OnSnowMapInit);
        SubscribeLocalEvent<SnowDriftComponent, StartCollideEvent>(OnSnowStartCollide);
        SubscribeLocalEvent<SnowDriftComponent, EndCollideEvent>(OnSnowEndCollide);
        SubscribeLocalEvent<SnowDriftComponent, InteractHandEvent>(OnInteractHand);
        SubscribeLocalEvent<SnowDriftComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<SnowDriftComponent, SnowClearDoAfterEvent>(OnSnowClearDoAfter);
        SubscribeLocalEvent<SnowDriftComponent, GetVerbsEvent<AlternativeVerb>>(OnGetAltVerbs);
        SubscribeLocalEvent<SnowDriftComponent, SnowballMakeDoAfterEvent>(OnSnowballMakeDoAfter);

        SubscribeLocalEvent<AffectedBySnowComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshMovementSpeed);
    }

    private void OnSnowAnchorChanged(Entity<SnowDriftComponent> ent, ref AnchorStateChangedEvent args)
    {
        if (_net.IsServer && !args.Anchored)
            QueueDel(ent);
    }

    private void OnSnowShutdown(Entity<SnowDriftComponent> ent, ref ComponentShutdown args)
    {
        if (!_physicsQuery.TryComp(ent, out var phys))
            return;

        _intersecting.Clear();
        _physics.GetContactingEntities((ent, phys), _intersecting);
        foreach (var contacting in _intersecting)
        {
            if (_affectedQuery.HasComp(contacting))
                _toUpdate.Add(contacting);
        }
    }

    private void OnSnowMapInit(Entity<SnowDriftComponent> ent, ref MapInitEvent args)
    {
        foreach (var intersecting in _physics.GetEntitiesIntersectingBody(ent, (int) CollisionGroup.MobLayer))
        {
            if (!_movementQuery.HasComp(intersecting))
                continue;

            EnsureComp<AffectedBySnowComponent>(intersecting);
            _toUpdate.Add(intersecting);
        }
    }

    private void OnSnowStartCollide(Entity<SnowDriftComponent> ent, ref StartCollideEvent args)
    {
        var other = args.OtherEntity;
        if (_net.IsServer && (_tileFireQuery.HasComp(other) || _igniteQuery.HasComp(other)))
        {
            QueueDel(ent);
            return;
        }

        if (_activeToggleChargingQuery.HasComp(other) || _xenoChargingQuery.HasComp(other))
        {
            _audio.PlayPredicted(ent.Comp.ClearSound, ent, other);
            if (_net.IsServer)
                QueueDel(ent);

            return;
        }

        if (!_movementQuery.HasComp(other))
            return;

        EnsureComp<AffectedBySnowComponent>(other);
        _toUpdate.Add(other);
    }

    private void OnSnowEndCollide(Entity<SnowDriftComponent> ent, ref EndCollideEvent args)
    {
        var other = args.OtherEntity;
        if (_affectedQuery.HasComp(other))
            _toUpdate.Add(other);
    }

    private void OnRefreshMovementSpeed(Entity<AffectedBySnowComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (!_physicsQuery.TryComp(ent, out var physics))
            return;

        var modifier = float.MaxValue;
        var hasSnow = false;

        _intersecting.Clear();
        _physics.GetContactingEntities((ent, physics), _intersecting);
        foreach (var contact in _intersecting)
        {
            if (!_snowQuery.TryComp(contact, out var snow))
                continue;

            var current = _xenoQuery.HasComp(ent) ? snow.XenoSpeedModifier : snow.MarineSpeedModifier;
            if (current < modifier)
                modifier = current;

            hasSnow = true;
        }

        if (hasSnow)
            args.ModifySpeed(modifier, modifier);
    }

    private void OnInteractHand(Entity<SnowDriftComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled || !_actionBlocker.CanInteract(args.User, ent))
            return;

        if (_xenoQuery.HasComp(args.User))
        {
            if (ent.Comp.XenoClearDelay <= TimeSpan.Zero)
            {
                _audio.PlayPredicted(ent.Comp.ClearSound, ent, args.User);
                if (_net.IsServer)
                    QueueDel(ent);

                args.Handled = true;
                return;
            }

            var xenoArgs = new DoAfterArgs(EntityManager, args.User, ent.Comp.XenoClearDelay, new SnowClearDoAfterEvent(), ent, target: ent)
            {
                BreakOnMove = true,
                BreakOnDamage = true,
                DuplicateCondition = DuplicateConditions.SameEvent,
            };

            _doAfter.TryStartDoAfter(xenoArgs);
            args.Handled = true;
            return;
        }

        var doAfterArgs = new DoAfterArgs(EntityManager, args.User, ent.Comp.HandClearDelay, new SnowClearDoAfterEvent(), ent, target: ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
            DuplicateCondition = DuplicateConditions.SameEvent,
        };

        if (_doAfter.TryStartDoAfter(doAfterArgs))
            _popup.PopupClient(Loc.GetString("stories-snow-clearing-hands"), ent, args.User);

        args.Handled = true;
    }

    private void OnInteractUsing(Entity<SnowDriftComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !_shovelQuery.TryComp(args.Used, out var shovel) || !_actionBlocker.CanInteract(args.User, ent))
            return;

        if (_itemToggleQuery.TryComp(args.Used, out var toggle) && !toggle.Activated)
        {
            _popup.PopupClient(Loc.GetString("stories-snow-unfold-shovel"), ent, args.User);
            args.Handled = true;
            return;
        }

        var delay = ent.Comp.ShovelClearDelay / MathF.Max(0.1f, shovel.SpeedModifier);
        var doAfterArgs = new DoAfterArgs(EntityManager, args.User, delay, new SnowClearDoAfterEvent(), ent, target: ent, used: args.Used)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
            DuplicateCondition = DuplicateConditions.SameEvent,
        };

        if (_doAfter.TryStartDoAfter(doAfterArgs))
            _popup.PopupClient(Loc.GetString("stories-snow-clearing-shovel"), ent, args.User);

        args.Handled = true;
    }

    private void OnSnowClearDoAfter(Entity<SnowDriftComponent> ent, ref SnowClearDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        if (args.Used is { } used)
        {
            if (!_shovelQuery.HasComp(used))
                return;

            if (_itemToggleQuery.TryComp(used, out var toggle) && !toggle.Activated)
                return;
        }

        _audio.PlayPredicted(ent.Comp.ClearSound, ent, args.User);
        if (_net.IsServer)
            QueueDel(ent);

        args.Handled = true;
    }

    private void OnGetAltVerbs(Entity<SnowDriftComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null || _xenoQuery.HasComp(args.User))
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Priority = 50,
            Text = Loc.GetString("stories-snow-make-snowball-verb"),
            Act = () => TryStartMakeSnowball(ent, user),
        });
    }

    private void TryStartMakeSnowball(Entity<SnowDriftComponent> ent, EntityUid user)
    {
        if (!_actionBlocker.CanInteract(user, ent))
            return;

        var doAfterArgs = new DoAfterArgs(EntityManager, user, ent.Comp.SnowballMakeDelay, new SnowballMakeDoAfterEvent(), ent, target: ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
            DuplicateCondition = DuplicateConditions.SameEvent,
        };

        if (_doAfter.TryStartDoAfter(doAfterArgs))
            _popup.PopupClient(Loc.GetString("stories-snow-making-snowball"), ent, user);
    }

    private void OnSnowballMakeDoAfter(Entity<SnowDriftComponent> ent, ref SnowballMakeDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        _audio.PlayPredicted(ent.Comp.ClearSound, ent, args.User);
        if (_net.IsServer)
        {
            var snowball = SpawnAtPosition(ent.Comp.SnowballPrototype, Transform(args.User).Coordinates);
            _hands.TryPickupAnyHand(args.User, snowball);
        }

        args.Handled = true;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_toUpdate.Count == 0)
            return;

        try
        {
            foreach (var uid in _toUpdate)
            {
                if (TerminatingOrDeleted(uid))
                    continue;

                _movementSpeed.RefreshMovementSpeedModifiers(uid);

                if (!_physicsQuery.TryComp(uid, out var physics))
                    continue;

                var stillOnSnow = false;
                _intersecting.Clear();
                _physics.GetContactingEntities((uid, physics), _intersecting);
                foreach (var contact in _intersecting)
                {
                    if (_snowQuery.HasComp(contact))
                    {
                        stillOnSnow = true;
                        break;
                    }
                }

                if (!stillOnSnow)
                    RemCompDeferred<AffectedBySnowComponent>(uid);
            }
        }
        finally
        {
            _toUpdate.Clear();
        }
    }
}
