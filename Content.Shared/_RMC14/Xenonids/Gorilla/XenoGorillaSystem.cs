using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Content.Shared._RMC14.Aura;
using Content.Shared._RMC14.Damage.ObstacleSlamming;
using Content.Shared._RMC14.Deferred;
using Content.Shared._RMC14.Movement;
using Content.Shared._RMC14.Xenonids.Rest;
using Content.Shared._RMC14.Xenonids.Plasma;
using Content.Shared._RMC14.Deafness;
using Content.Shared._RMC14.Stun;
using Content.Shared._RMC14.BlurredVision;
using Content.Shared.Flash.Components;
using Content.Shared.StatusEffect;
using Content.Shared.Sprite;
using System.Numerics;
using Content.Shared._RMC14.Actions;
using Content.Shared._RMC14.Marines;
using Content.Shared._RMC14.Armor;
using Content.Shared._RMC14.Pulling;
using Content.Shared._RMC14.Shields;
using Content.Shared.Actions;
using Content.Shared.Coordinates;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Maps;
using Content.Shared.Physics;
using Content.Shared.Construction.Components;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Movement.Systems;
using Content.Shared.Movement.Events;
using Content.Shared.Popups;
using Content.Shared.Stunnable;
using Content.Shared.ActionBlocker;
using Content.Shared.Standing;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Weapons.Melee;
using Content.Shared._RMC14.Weapons.Melee;
using Robust.Shared.GameStates;
using Robust.Shared.Containers;
using Robust.Shared.Map.Components;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Content.Shared.Tag;

namespace Content.Shared._RMC14.Xenonids.Gorilla;

public sealed partial class XenoGorillaGroundSlamEvent : InstantActionEvent;
public sealed partial class XenoGorillaRageEvent : InstantActionEvent;
public sealed partial class XenoGorillaDashEvent : EntityTargetActionEvent;
public sealed partial class XenoGorillaSweepEvent : InstantActionEvent;

[RegisterComponent]
public sealed partial class XenoGorillaDashComboComponent : Component
{
    public EntityUid Gorilla;
    public TimeSpan ExpiresAt;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class XenoGorillaComponent : Component
{
    [DataField] public float GrabRange = 1.75f;
    [DataField] public float GrabMaxMass = 400f;
    [DataField] public float MarineHeldSpeedMultiplier = 0.45f;
    [DataField] public float RageMarineHeldSpeedMultiplier = 0.35f;
    [DataField] public TimeSpan MarineGrabMaxDuration = TimeSpan.FromSeconds(8);
    [DataField] public TimeSpan MarineGrabBreakFreeTime = TimeSpan.FromSeconds(3);
    [DataField] public TimeSpan MarineGrabImmunity = TimeSpan.FromSeconds(2);
    [DataField] public TimeSpan RockPullCooldown = TimeSpan.FromSeconds(18);
    [DataField] public TimeSpan RockPullRageCooldown = TimeSpan.FromSeconds(25);
    [DataField] public float RockHeldSpeedMultiplier = 0.75f;
    [DataField] public float RockRageHeldSpeedMultiplier = 0.6f;
    [DataField] public TimeSpan ThrowWindup = TimeSpan.FromSeconds(0.5);
    [DataField] public float ThrowRange = 8f;
    [DataField] public float ThrowMinRange = 1.5f;
    [DataField] public float ThrowSpeed = 15f;
    [DataField] public float MarineThrowRange = 6f;
    [DataField] public float RageMarineThrowRange = 8f;
    [DataField] public float RageThrowMultiplier = 1.5f;
    [DataField] public float WeightMin = 50f;
    [DataField] public float WeightMax = 500f;
    [DataField] public float WeightSpeedPenalty = 0.35f;
    [DataField] public float WeightWindupPenalty = 1f;
    [DataField] public float WeightCooldownPenalty = 0.8f;
    [DataField] public float MarineBaseWeight = 100f;
    [DataField] public float ArmorWeightMultiplier = 4f;
    [DataField] public float MarineWeightMin = 100f;
    [DataField] public float MarineWeightMax = 400f;
    [DataField] public float MarineWeightSpeedPenalty = 0.5f;
    [DataField] public float MarineWeightWindupPenalty = 1.5f;
    [DataField] public float MarineWeightCooldownPenalty = 1f;
    [DataField] public int ThrowPlasmaCost = 5;
    [DataField] public EntProtoId RockPrototype = "XenoGorillaBoulder";
    [DataField] public TimeSpan RockPullDelay = TimeSpan.FromSeconds(2.5);
    [DataField] public TimeSpan RockPullRageDelay = TimeSpan.FromSeconds(3);
    [DataField] public SoundSpecifier RockPullStartSound = new SoundPathSpecifier("/Audio/_RMC14/Xeno/burrowing_b.ogg");
    [DataField] public SoundSpecifier RockPullFinishSound = new SoundPathSpecifier("/Audio/_RMC14/Xeno/burrowoff.ogg");
    [DataField] public bool AllowGrabSmallDrone;
    [DataField] public DamageSpecifier SmallDroneImpactLethalDamage = new() { DamageDict = { ["Blunt"] = 1000 } };
    [DataField] public XenoGorillaThrowableData DefaultThrowable = new();
    [DataField] public DamageSpecifier MarineProjectileDamage = new() { DamageDict = { ["Blunt"] = 40 } };
    [DataField] public DamageSpecifier MarineProjectileStructureDamage = new() { DamageDict = { ["Blunt"] = 100 } };
    [DataField] public DamageSpecifier RageMarineProjectileStructureDamage = new() { DamageDict = { ["Blunt"] = 150 } };
    [DataField] public DamageSpecifier SmallDroneProjectileDamage = new() { DamageDict = { ["Blunt"] = 25 } };
    [DataField] public DamageSpecifier SmallDroneProjectileStructureDamage = new() { DamageDict = { ["Blunt"] = 50 } };
    [DataField] public DamageSpecifier MarineProjectileLandDamage = new() { DamageDict = { ["Blunt"] = 30 } };
    [DataField] public TimeSpan ConcussionDazeTime = TimeSpan.FromSeconds(6);
    [DataField] public TimeSpan ConcussionDeafTime = TimeSpan.FromSeconds(4);
    [DataField] public TimeSpan ConcussionBlurTime = TimeSpan.FromSeconds(5);
    [DataField] public TimeSpan ConcussionFlashTime = TimeSpan.FromSeconds(2);
    [DataField] public DamageSpecifier SlamDamage = new();
    [DataField] public DamageSpecifier DashDamage = new();
    [DataField] public TimeSpan KnockdownTime = TimeSpan.FromSeconds(2);
    [DataField] public TimeSpan SlamKnockdownTime = TimeSpan.FromSeconds(1.25);
    [DataField] public TimeSpan MarineThrowKnockdownTime = TimeSpan.FromSeconds(2);
    [DataField] public TimeSpan RageDuration = TimeSpan.FromSeconds(8);
    [DataField] public FixedPoint2 RageShield = 250;
    [DataField] public float RageMultiplier = 1.3f;
    [DataField] public float RageDamageMultiplier = 1.2f;
    [DataField] public float PostRageSpeedMultiplier = 1.08f;
    [DataField] public TimeSpan PostRageSpeedDuration = TimeSpan.FromSeconds(5);
    [DataField] public float DashRange = 5.7f;
    [DataField] public float DashStartSpeed = 11.8f;
    [DataField] public float DashMaxSpeed = 29.8f;
    [DataField] public float DashAcceleration = 84.8f;
    [DataField] public float SweepRadius = 1.75f;
    [DataField] public float SweepReachPadding = 0.35f;
    [DataField] public float SweepAngle = 130f;
    [DataField] public float SweepRatePenalty = 0.15f;
    [DataField] public int SlamTileRange = 2;
    [DataField] public float SlamDamageRadius = 1.5f;

    [DataField] public EntProtoId SlamEffect = "CMEffectSelfStomp";
    [DataField] public EntProtoId HitEffect = "CMEffectPunch";
    [DataField] public EntProtoId RageEffect = "RMCEffectEmpowerTantrum";
    [DataField] public EntProtoId DashImpactEffect = "CMEffectPunch";
    [DataField] public EntProtoId DashFailEffect = "RMCEffectXenoTelegraphRed";
    [DataField] public EntProtoId RageEndEffect = "RMCEffectEmpowerTantrum";
    [DataField] public EntProtoId SweepHitEffect = "RMCEffectExtraSlash";

    [DataField] public SoundSpecifier SlamSound = new SoundPathSpecifier("/Audio/_RMC14/Xeno/alien_footstep_charge1.ogg");
    [DataField] public SoundSpecifier HitSound = new SoundPathSpecifier("/Audio/_RMC14/Xeno/alien_claw_flesh1.ogg");
    [DataField] public SoundSpecifier RoarSound = new SoundCollectionSpecifier("XenoRoar");
    [DataField] public SoundSpecifier DashLaunchSound = new SoundPathSpecifier("/Audio/_RMC14/Xeno/alien_footstep_charge2.ogg");
    [DataField] public SoundSpecifier DashImpactSound = new SoundPathSpecifier("/Audio/_RMC14/Xeno/alien_claw_block.ogg");
    [DataField] public SoundSpecifier DashFailSound = new SoundPathSpecifier("/Audio/_RMC14/Xeno/alien_growl1.ogg");
    [DataField] public SoundSpecifier SweepSwingSound = new SoundPathSpecifier("/Audio/_RMC14/Weapons/alien_claw_swipe.ogg", AudioParams.Default.WithVariation(0.1f).WithVolume(-5));
    [DataField] public SoundSpecifier SweepHitSound = new SoundCollectionSpecifier("RCMXenoClaw");
    [DataField] public SoundSpecifier RageEndSound = new SoundPathSpecifier("/Audio/_RMC14/Xeno/alien_hiss1.ogg");
    [DataField] public SoundSpecifier ThrowSound = new SoundPathSpecifier("/Audio/_RMC14/Xeno/alien_pounce.ogg");
    [DataField] public SoundSpecifier ThrowHitMarineSound = new SoundPathSpecifier("/Audio/_RMC14/Bullets/impact_flesh_1.ogg");
    [DataField] public SoundSpecifier ThrowHitStructureSound = new SoundPathSpecifier("/Audio/_RMC14/Structures/metalhit.ogg");
    [DataField] public SoundSpecifier ThrowLandSound = new SoundPathSpecifier("/Audio/_RMC14/Entrenching/thud.ogg");
    [DataField] public SoundSpecifier ThrowDestroySound = new SoundPathSpecifier("/Audio/_RMC14/Xeno/alien_resin_break1.ogg");
    [DataField] public SoundSpecifier ThrowImpactSound = new SoundPathSpecifier("/Audio/_RMC14/Effects/meteorimpact.ogg");

    public MapCoordinates ThrowAim;
    public EntityUid? ThrowTarget;
    public bool Throwing;

    [AutoNetworkedField] public bool Enraged;
    [AutoNetworkedField] public bool PostRageSpeedActive;
    [AutoNetworkedField] public bool Sweeping;
    public TimeSpan RageEndsAt;
    public TimeSpan PostRageSpeedEndsAt;
}

public sealed partial class XenoGorillaSystem : EntitySystem
{
    private static readonly ProtoId<TagPrototype> WallTag = "Wall";
    private const string LesserDroneId = "CMXenoLesserDrone";

    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedRMCActionsSystem _rmcActions = default!;
    [Dependency] private readonly SharedActionsSystem _actions = default!;
    [Dependency] private readonly SharedInteractionSystem _interaction = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly SharedMapSystem _maps = default!;
    [Dependency] private readonly SharedStunSystem _stun = default!;
    [Dependency] private readonly RMCSizeStunSystem _sizeStun = default!;
    [Dependency] private readonly RMCDeferredPhysicsSystem _deferredPhysics = default!;
    [Dependency] private readonly DamageableSystem _damage = default!;
    [Dependency] private readonly XenoSystem _xeno = default!;
    [Dependency] private readonly SharedAuraSystem _aura = default!;
    [Dependency] private readonly XenoShieldSystem _shield = default!;
    [Dependency] private readonly MovementSpeedModifierSystem _movement = default!;
    [Dependency] private readonly RMCPullingSystem _pulling = default!;
    [Dependency] private readonly RMCObstacleSlammingSystem _obstacles = default!;
    [Dependency] private readonly ThrowingSystem _throwing = default!;
    [Dependency] private readonly SharedPhysicsSystem _physics = default!;
    [Dependency] private readonly SharedContainerSystem _containers = default!;
    [Dependency] private readonly ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private readonly StandingStateSystem _standing = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedScaleVisualsSystem _scaleVisuals = default!;
    [Dependency] private readonly XenoPlasmaSystem _plasma = default!;
    [Dependency] private readonly TurfSystem _turf = default!;
    [Dependency] private readonly TagSystem _tag = default!;
    [Dependency] private readonly SharedDeafnessSystem _deafness = default!;
    [Dependency] private readonly RMCDazedSystem _dazed = default!;
    [Dependency] private readonly StatusEffectsSystem _statusEffects = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly INetManager _net = default!;
    [Dependency] private readonly SharedRMCLagCompensationSystem _lagCompensation = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<XenoGorillaComponent, XenoGorillaGroundSlamEvent>(OnSlam);
        SubscribeLocalEvent<XenoGorillaComponent, XenoGorillaRageEvent>(OnRage);
        SubscribeLocalEvent<XenoGorillaComponent, XenoGorillaDashEvent>(OnDash);
        SubscribeLocalEvent<XenoGorillaComponent, XenoGorillaSweepEvent>(OnSweep);
        SubscribeLocalEvent<XenoGorillaComponent, RefreshMovementSpeedModifiersEvent>(OnSpeed);
        SubscribeLocalEvent<XenoGorillaComponent, BeforeDamageChangedEvent>(OnGorillaBeforeDamageChanged);
        SubscribeLocalEvent<XenoGorillaComponent, GetMeleeAttackRateEvent>(OnAttackRate);
        SubscribeLocalEvent<XenoGorillaComponent, MeleeHitEvent>(OnGorillaMeleeHit);
        SubscribeLocalEvent<XenoGorillaComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<XenoGorillaComponent, XenoGorillaGrabEvent>(OnGrab);
        SubscribeLocalEvent<XenoGorillaComponent, XenoGorillaDropHeldEvent>(OnDropHeld);
        SubscribeLocalEvent<XenoGorillaHeldItemComponent, XenoGorillaBreakFreeDoAfter>(OnBreakFreeDoAfter);
        SubscribeLocalEvent<XenoGorillaHeldItemComponent, MoveInputEvent>(OnHeldMarineMoveInput);
        SubscribeNetworkEvent<XenoGorillaDropHeldEvent>(OnNetworkDropHeld);
        SubscribeLocalEvent<XenoGorillaHeldItemComponent, PreventCollideEvent>(OnHeldPreventCollide);
        SubscribeLocalEvent<XenoGorillaHeldItemComponent, EntityTerminatingEvent>(OnHeldTerminating);
        SubscribeLocalEvent<XenoGorillaHeldComponent, EntityTerminatingEvent>(OnGorillaTerminating);
        SubscribeLocalEvent<XenoGorillaHeldItemComponent, StandAttemptEvent>(OnHeldStandAttempt);
        SubscribeLocalEvent<XenoGorillaHeldItemComponent, UpdateCanMoveEvent>(OnHeldCanMove);
        SubscribeLocalEvent<XenoGorillaComponent, XenoRestEvent>(OnRest);
        SubscribeLocalEvent<XenoGorillaComponent, StunnedEvent>(OnStunned);
        SubscribeLocalEvent<DidEquipEvent>(OnMarineDidEquip);
        SubscribeLocalEvent<DidUnequipEvent>(OnMarineDidUnequip);
        SubscribeLocalEvent<XenoGorillaComponent, BeforeMeleeAttackEvent>(OnBeforeMeleeAttack);
        SubscribeLocalEvent<XenoGorillaHeldComponent, GetMeleeWeaponEvent>(OnGetHeldMeleeWeapon);
        SubscribeLocalEvent<XenoGorillaComponent, XenoGorillaRockPullEvent>(OnRockPull);
        SubscribeLocalEvent<XenoGorillaComponent, XenoGorillaRockPullDoAfter>(OnRockPullDoAfter);
        SubscribeLocalEvent<XenoGorillaComponent, XenoGorillaThrowDoAfter>(OnThrowDoAfter);
        SubscribeLocalEvent<XenoGorillaThrownComponent, ThrowDoHitEvent>(OnGorillaThrowHit);
        SubscribeLocalEvent<XenoGorillaThrownComponent, PreventCollideEvent>(OnGorillaThrownPreventCollide);
        SubscribeLocalEvent<XenoGorillaThrownComponent, LandEvent>(OnGorillaThrowLand);
        SubscribeLocalEvent<XenoGorillaThrownComponent, StopThrowEvent>(OnGorillaThrowStopped);
        SubscribeLocalEvent<XenoGorillaDashingComponent, ThrowDoHitEvent>(OnDashThrowHit);
        SubscribeLocalEvent<XenoGorillaDashingComponent, PreventCollideEvent>(OnDashPreventCollide);
        SubscribeLocalEvent<XenoGorillaDashingComponent, PhysicsSleepEvent>(OnDashSleep);
        SubscribeLocalEvent<XenoGorillaDashingComponent, ComponentRemove>(OnDashRemove);
    }

    private bool CanHit(EntityUid user, EntityUid target)
        => user != target && HasComp<MarineComponent>(target) &&
           _xeno.CanAbilityAttackTarget(user, target);

    private bool IsGorillaEntityGone(EntityUid uid)
        => TerminatingOrDeleted(uid) || EntityManager.IsQueuedForDeletion(uid);

    private void OnNetworkDropHeld(XenoGorillaDropHeldEvent args, EntitySessionEventArgs session)
    {
        if (session.SenderSession.AttachedEntity is not { } user ||
            !TryComp(user, out XenoGorillaComponent? gorilla))
            return;

        DropHeld(user);
    }

    private HashSet<Entity<MobStateComponent>> NearbyMobs(EntityUid uid, float range)
    {
        var result = new HashSet<Entity<MobStateComponent>>();
        _lookup.GetEntitiesInRange(uid.ToCoordinates(), range, result);
        return result;
    }

    private void OnSlam(Entity<XenoGorillaComponent> ent, ref XenoGorillaGroundSlamEvent args)
    {
        var uid = ent.Owner;
        var xform = Transform(uid);
        if (args.Handled || xform.GridUid is not { } gridUid ||
            !TryComp<MapGridComponent>(gridUid, out var grid) ||
            !_rmcActions.TryUseAction(args))
            return;

        args.Handled = true;
        if (!_net.IsServer)
            return;

        EntityUid? droppedMarine = null;
        if (TryComp(uid, out XenoGorillaHeldComponent? held) && held.IsMarine)
        {
            var marine = held.Held;
            if (Exists(marine) && !IsGorillaEntityGone(marine))
            {
                DealDamage(uid, marine, new DamageSpecifier { DamageDict = { ["Blunt"] = 90 } });
                if (!IsGorillaEntityGone(marine))
                {
                    var immune = EnsureComp<XenoGorillaGrabImmuneComponent>(marine);
                    immune.ExpiresAt = _timing.CurTime + ent.Comp.MarineGrabImmunity;
                    droppedMarine = marine;
                }
            }
            DropHeld(uid);

            // Gorilla: DropHeld stands the Marine up, so knock them down afterwards as part of the slam.
            if (droppedMarine is { } dropped && !IsGorillaEntityGone(dropped))
                KnockDown(ent, dropped, ent.Comp.SlamKnockdownTime);
        }

        _audio.PlayPvs(ent.Comp.SlamSound, uid);
        SpawnAttachedTo(ent.Comp.SlamEffect, uid.ToCoordinates());

        var center = _maps.TileIndicesFor(gridUid, grid, xform.Coordinates);
        var origin = _transform.GetMapCoordinates(uid);
        var tileRange = Math.Max(ent.Comp.SlamTileRange, 1);
        var checkRadius = MathF.Max(3f, tileRange * 1.5f + 0.5f);
        foreach (var mob in NearbyMobs(uid, checkRadius))
        {
            var target = mob.Owner;
            if (target == droppedMarine)
                continue;

            var other = Transform(target);
            if (other.GridUid != gridUid || !CanHit(uid, target))
                continue;

            var tile = _maps.TileIndicesFor(gridUid, grid, other.Coordinates);
            if (Math.Abs(tile.X - center.X) > tileRange || Math.Abs(tile.Y - center.Y) > tileRange ||
                !_interaction.InRangeUnobstructed(uid, target, range: checkRadius))
                continue;

            KnockDown(ent, target, ent.Comp.SlamKnockdownTime);
            _audio.PlayPvs(ent.Comp.HitSound, target);
            SpawnAttachedTo(ent.Comp.HitEffect, target.ToCoordinates());
            if (origin.InRange(_transform.GetMapCoordinates(target), ent.Comp.SlamDamageRadius))
            {
                var slamDamage = ent.Comp.SlamDamage;
                if (TryComp<XenoGorillaDashComboComponent>(target, out var combo) &&
                    combo.Gorilla == uid && _timing.CurTime < combo.ExpiresAt)
                {
                    // Gorilla: a Ground Slam against a recently Dash-knocked target is the combo finisher.
                    slamDamage *= 1.25f;
                    RemCompDeferred<XenoGorillaDashComboComponent>(target);
                }

                DealDamage(uid, target, slamDamage);
            }
        }
    }

    private void OnRage(Entity<XenoGorillaComponent> ent, ref XenoGorillaRageEvent args)
    {
        if (args.Handled || ent.Comp.Enraged || !_rmcActions.TryUseAction(args))
            return;

        args.Handled = true;
        if (!_net.IsServer)
            return;

        ent.Comp.Enraged = true;
        ent.Comp.PostRageSpeedActive = false;
        _audio.PlayPvs(ent.Comp.RoarSound, ent.Owner);
        ent.Comp.RageEndsAt = _timing.CurTime + ent.Comp.RageDuration;
        _shield.ApplyShield(ent.Owner, XenoShieldSystem.ShieldType.Gorilla, ent.Comp.RageShield);
        Dirty(ent);
        _movement.RefreshMovementSpeedModifiers(ent.Owner);
        _aura.GiveAura(ent.Owner, Color.FromHex("#A31010"), ent.Comp.RageDuration);
        SpawnAttachedTo(ent.Comp.RageEffect, ent.Owner.ToCoordinates());
    }

    private void OnSpeed(EntityUid uid, XenoGorillaComponent comp, RefreshMovementSpeedModifiersEvent args)
    {
        if (comp.Enraged)
            args.ModifySpeed(comp.RageMultiplier, comp.RageMultiplier);
        else if (comp.PostRageSpeedActive)
            args.ModifySpeed(comp.PostRageSpeedMultiplier, comp.PostRageSpeedMultiplier);

        if (TryComp<XenoGorillaHeldComponent>(uid, out var held))
        {
            var multiplier = GetHeldSpeedMultiplier(comp, held);
            args.ModifySpeed(multiplier, multiplier);
        }
    }

    private float GetHeldSpeedMultiplier(XenoGorillaComponent gorilla, XenoGorillaHeldComponent held)
    {
        var rage = RageActive(gorilla);
        float multiplier;
        if (held.IsMarine)
            multiplier = rage ? gorilla.RageMarineHeldSpeedMultiplier : gorilla.MarineHeldSpeedMultiplier;
        else if (held.IsBoulder)
            multiplier = rage ? gorilla.RockRageHeldSpeedMultiplier : gorilla.RockHeldSpeedMultiplier;
        else if (TryComp(held.Held, out XenoGorillaThrowableComponent? throwable))
            multiplier = rage ? throwable.RageHeldSpeedMultiplier : throwable.HeldSpeedMultiplier;
        else
            multiplier = rage ? gorilla.DefaultThrowable.RageHeldSpeedMultiplier : gorilla.DefaultThrowable.HeldSpeedMultiplier;

        var weightFactor = GetWeightFactor(gorilla, held);
        var weightPenalty = held.IsMarine ? gorilla.MarineWeightSpeedPenalty : gorilla.WeightSpeedPenalty;
        return multiplier * (1f - weightPenalty * weightFactor);
    }

    private float GetEntityWeight(EntityUid uid)
    {
        if (TryComp(uid, out XenoGorillaWeightComponent? weight))
            return weight.Weight;

        return TryComp(uid, out PhysicsComponent? physics) ? physics.Mass : 100f;
    }

    private float GetMarineWeight(XenoGorillaComponent gorilla, EntityUid marine)
    {
        var armor = new CMGetArmorEvent(SlotFlags.OUTERCLOTHING | SlotFlags.INNERCLOTHING);
        RaiseLocalEvent(marine, ref armor);
        var score = armor.Melee + armor.Bullet + armor.ExplosionArmor * 0.5f + armor.Bio * 0.25f;
        return gorilla.MarineBaseWeight + score * gorilla.ArmorWeightMultiplier;
    }

    private float GetWeightFactor(XenoGorillaComponent gorilla, XenoGorillaHeldComponent held)
    {
        var marine = held.IsMarine;
        var weight = marine ? GetMarineWeight(gorilla, held.Held) : GetEntityWeight(held.Held);
        var min = marine ? gorilla.MarineWeightMin : gorilla.WeightMin;
        var max = marine ? gorilla.MarineWeightMax : gorilla.WeightMax;
        return Math.Clamp((weight - min) / Math.Max(max - min, 1f), 0f, 1f);
    }

    private void OnMarineDidEquip(DidEquipEvent args)
    {
        if (HasComp<CMArmorComponent>(args.Equipment))
            RefreshHeldMarineSpeed(args.Equipee);
    }

    private void OnMarineDidUnequip(DidUnequipEvent args)
    {
        if (HasComp<CMArmorComponent>(args.Equipment))
            RefreshHeldMarineSpeed(args.Equipee);
    }

    private void RefreshHeldMarineSpeed(EntityUid marine)
    {
        if (!TryComp(marine, out XenoGorillaHeldItemComponent? heldItem) ||
            !TryComp(heldItem.Holder, out XenoGorillaHeldComponent? held) ||
            !held.IsMarine)
            return;

        _movement.RefreshMovementSpeedModifiers(heldItem.Holder);
    }

    private bool RageActive(XenoGorillaComponent comp)
        => comp.Enraged && _timing.CurTime < comp.RageEndsAt;

    private void OnGorillaBeforeDamageChanged(Entity<XenoGorillaComponent> ent, ref BeforeDamageChangedEvent args)
    {
        // Only positive damage is transferred; heals stay on the Gorilla.
        if (!_net.IsServer || args.Cancelled || args.Damage.Empty || !args.Damage.AnyPositive())
            return;

        if (!TryComp(ent.Owner, out XenoGorillaHeldComponent? held) ||
            IsGorillaEntityGone(held.Held))
            return;

        // Do not bounce damage caused by the held entity itself back onto it.
        if (args.Origin == held.Held || args.Source == held.Held)
            return;

        if (!TryComp(held.Held, out DamageableComponent? heldDamageable))
            return;

        var transferred = new DamageSpecifier(args.Damage);
        var result = _damage.TryChangeDamage(held.Held, transferred, damageable: heldDamageable,
            origin: args.Origin, tool: args.Source);

        // Cancel the original damage only when the cargo actually accepted the transfer.
        if (result == null)
            return;

        args.Damage = new DamageSpecifier();
        args.Cancelled = true;

        if (IsGorillaEntityGone(held.Held) ||
            (TryComp(held.Held, out MobStateComponent? mob) && _mobState.IsDead(held.Held)))
            DropHeld(ent.Owner);
    }

    public DamageSpecifier ModifyDamage(EntityUid target, EntityUid? origin, DamageSpecifier damage)
    {
        if (!_net.IsServer)
            return damage;

        var boost = origin != target &&
                    TryComp<XenoGorillaComponent>(origin, out var attacker) && RageActive(attacker)
            ? attacker.RageDamageMultiplier
            : 1f;

        if (boost == 1f)
            return damage;

        var result = new DamageSpecifier(damage);
        foreach (var (type, original) in damage.DamageDict)
        {
            if (original <= FixedPoint2.Zero)
                continue;

            result.DamageDict[type] = original * boost;
        }

        return result;
    }

    private void OnDash(Entity<XenoGorillaComponent> ent, ref XenoGorillaDashEvent args)
    {
        if (args.Handled || HasComp<XenoGorillaDashingComponent>(ent) ||
            !CanStartDash(ent, args.Target) ||
            !_rmcActions.CanUseActionPopup(args.Performer, args.Action.Owner, args.Target))
            return;

        var origin = _transform.GetMapCoordinates(ent.Owner);
        var targetCoordinates = _lagCompensation.GetCoordinates(args.Target, ent.Owner);
        var targetMap = _transform.ToMapCoordinates(targetCoordinates);
        var direction = targetMap.Position - origin.Position;
        if (targetMap.MapId != origin.MapId || direction.LengthSquared() <= 0.0001f)
            return;

        if (!_rmcActions.TryUseAction(args))
            return;

        args.Handled = true;

        var distance = MathF.Min(ent.Comp.DashRange, direction.Length());
        direction = Vector2.Normalize(direction);
        var dashing = EnsureComp<XenoGorillaDashingComponent>(ent.Owner);
        dashing.Origin = origin;
        dashing.Direction = direction;
        dashing.Distance = distance;
        dashing.CurrentSpeed = ent.Comp.DashStartSpeed;
        dashing.EndAt = _timing.CurTime + TimeSpan.FromSeconds(distance / MathF.Max(ent.Comp.DashStartSpeed, 1f) + 0.5f);
        Dirty(ent.Owner, dashing);

        if (TryComp<RMCObstacleSlamImmuneComponent>(ent.Owner, out var existingSlamImmune))
        {
            dashing.HadSlamImmunity = true;
            dashing.PreviousSlamImmuneExpireAt = existingSlamImmune.ExpireAt;
        }

        _pulling.TryStopAllPullsFromAndOn(ent.Owner);
        _obstacles.MakeImmune(ent.Owner, (float) (dashing.EndAt - _timing.CurTime).TotalSeconds + 0.5f);
        _audio.PlayPredicted(ent.Comp.DashLaunchSound, ent.Owner, ent.Owner);

        if (!TryComp(ent.Owner, out PhysicsComponent? physics))
        {
            StopDash((ent.Owner, dashing), true);
            return;
        }

        _physics.ResetDynamics(ent.Owner, physics);

        // Shared throwing path, as for Defender Headbutt / Bulwark Plate Bash.
        _throwing.TryThrow(ent.Owner, direction * distance, baseThrowSpeed: 1f,
            pushbackRatio: 0f, recoil: false, animated: false, playSound: false, doSpin: false, rotate: false);

        // The dash drives its own acceleration and stop; prevent ThrownItemSystem from auto-landing mid-dash.
        if (TryComp(ent.Owner, out ThrownItemComponent? thrown))
        {
            thrown.LandTime = _timing.CurTime + TimeSpan.FromMinutes(1);
            Dirty(ent.Owner, thrown);
        }

        _physics.SetLinearVelocity(ent.Owner, direction * ent.Comp.DashStartSpeed, body: physics);
        _physics.SetBodyStatus(ent.Owner, physics, BodyStatus.InAir);
    }

    private bool CanStartDash(Entity<XenoGorillaComponent> ent, EntityUid target)
    {
        var uid = ent.Owner;
        if (!_mobState.IsAlive(uid) || !HasComp<PhysicsComponent>(uid) ||
            !_mobState.IsAlive(target) || !CanHit(uid, target))
            return false;

        var from = _transform.GetMapCoordinates(uid);
        var to = _transform.GetMapCoordinates(target);
        return from.InRange(to, ent.Comp.DashRange) &&
               (to.Position - from.Position).LengthSquared() > 0.0001f &&
               _interaction.InRangeUnobstructed(uid, target, range: ent.Comp.DashRange);
    }

    private void OnDashThrowHit(Entity<XenoGorillaDashingComponent> ent, ref ThrowDoHitEvent args)
    {
        var target = args.Target;
        if (ent.Comp.Hit || target == ent.Owner)
            return;

        if (!CanHit(ent.Owner, target))
        {
            StopDash(ent, true);
            return;
        }

        if (!_net.IsServer)
        {
            StopDash(ent, false);
            return;
        }

        HandleDashHit(ent, target);
    }

    private void HandleDashHit(Entity<XenoGorillaDashingComponent> ent, EntityUid target)
    {
        if (!_net.IsServer || ent.Comp.Hit || !_mobState.IsAlive(ent.Owner) || !_mobState.IsAlive(target) ||
            !CanHit(ent.Owner, target))
            return;

        ent.Comp.Hit = true;
        Dirty(ent.Owner, ent.Comp);
        var grabArmed = ent.Comp.GrabArmed;
        var origin = _transform.GetMapCoordinates(ent.Owner);

        if (TryComp(ent.Owner, out PhysicsComponent? physics))
        {
            _physics.SetLinearVelocity(ent.Owner, Vector2.Zero, body: physics);
            _physics.SetBodyStatus(ent.Owner, physics, BodyStatus.OnGround);
        }

        var gorilla = Comp<XenoGorillaComponent>(ent.Owner);
        if (grabArmed && !TryComp(ent.Owner, out XenoGorillaHeldComponent? _) &&
            HasComp<MarineComponent>(target) && !HasComp<XenoGorillaGrabImmuneComponent>(target))
        {
            if (Grab((ent.Owner, gorilla), target, marine: true))
            {
                FinishDashHit(ent);
                return;
            }
        }

        KnockDown((ent.Owner, gorilla), target);
        _audio.PlayPvs(gorilla.HitSound, target);
        _audio.PlayPvs(gorilla.DashImpactSound, ent.Owner);
        SpawnAttachedTo(gorilla.HitEffect, target.ToCoordinates());
        SpawnAttachedTo(gorilla.DashImpactEffect, ent.Owner.ToCoordinates());
        DealDamage(ent.Owner, target, gorilla.DashDamage);

        if (IsGorillaEntityGone(target))
        {
            FinishDashHit(ent);
            return;
        }

        _pulling.TryStopPullsOn(target);
        _sizeStun.KnockBack(target, origin, 0.3f, 0.6f, 15f, true);

        var combo = EnsureComp<XenoGorillaDashComboComponent>(target);
        combo.Gorilla = ent.Owner;
        combo.ExpiresAt = _timing.CurTime + TimeSpan.FromSeconds(2);

        FinishDashHit(ent);
    }

    private void FinishDashHit(Entity<XenoGorillaDashingComponent> ent)
    {
        _deferredPhysics.TryQueueLandAndStopThrow(ent.Owner);
        RemCompDeferred<XenoGorillaDashingComponent>(ent.Owner);
    }

    private bool TryFindDashTarget(EntityUid uid, MapCoordinates origin, Vector2 direction, float distance, out EntityUid target)
    {
        target = default;
        if (distance <= 0f)
            return false;

        const float contactRadius = 0.85f;
        var midpoint = origin.Position + direction * (distance * 0.5f);
        var searchRadius = distance * 0.5f + contactRadius;
        var found = false;
        var bestAlong = float.MaxValue;

        foreach (var mob in _lookup.GetEntitiesInRange<MobStateComponent>(
                     new MapCoordinates(midpoint, origin.MapId), searchRadius))
        {
            var candidate = mob.Owner;
            if (candidate == uid || !CanHit(uid, candidate))
                continue;

            var candidatePos = _transform.GetMapCoordinates(candidate);
            if (candidatePos.MapId != origin.MapId)
                continue;

            var toCandidate = candidatePos.Position - origin.Position;
            var along = Vector2.Dot(toCandidate, direction);
            if (along < -contactRadius || along > distance + contactRadius)
                continue;

            var closest = origin.Position + direction * Math.Clamp(along, 0f, distance);
            if ((candidatePos.Position - closest).LengthSquared() > contactRadius * contactRadius)
                continue;

            if (along >= bestAlong)
                continue;

            bestAlong = along;
            target = candidate;
            found = true;
        }

        return found;
    }

    private void OnDashPreventCollide(Entity<XenoGorillaDashingComponent> ent, ref PreventCollideEvent args)
    {
        if (HasComp<MobStateComponent>(args.OtherEntity) && !CanHit(ent.Owner, args.OtherEntity))
            args.Cancelled = true;
    }

    private void OnDashSleep(Entity<XenoGorillaDashingComponent> ent, ref PhysicsSleepEvent args)
    {
        StopDash(ent, !ent.Comp.Hit);
    }

    private void OnDashRemove(Entity<XenoGorillaDashingComponent> ent, ref ComponentRemove args)
    {
        if (!_net.IsServer)
            return;

        if (ent.Comp.HadSlamImmunity &&
            ent.Comp.PreviousSlamImmuneExpireAt is { } previous)
        {
            var remaining = previous - _timing.CurTime;
            if (remaining > TimeSpan.Zero)
                _obstacles.MakeImmune(ent.Owner, (float) remaining.TotalSeconds);
            else
                RemComp<RMCObstacleSlamImmuneComponent>(ent.Owner);
        }
        else
        {
            RemComp<RMCObstacleSlamImmuneComponent>(ent.Owner);
        }
    }

    private void OnMobStateChanged(Entity<XenoGorillaComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState == MobState.Alive)
            return;

        DropHeld(ent.Owner);
        if (_net.IsServer && TryComp(ent.Owner, out XenoGorillaDashingComponent? dashing))
            StopDash((ent.Owner, dashing), true);
    }

    private void StopDash(Entity<XenoGorillaDashingComponent> ent, bool failed)
    {
        if (TryComp(ent.Owner, out PhysicsComponent? physics))
        {
            _physics.SetLinearVelocity(ent.Owner, Vector2.Zero, body: physics);
            _physics.SetBodyStatus(ent.Owner, physics, BodyStatus.OnGround);
        }

        if (failed && _net.IsServer && TryComp(ent.Owner, out XenoGorillaComponent? gorilla))
        {
            _audio.PlayPvs(gorilla.DashFailSound, ent.Owner);
            SpawnAttachedTo(gorilla.DashFailEffect, ent.Owner.ToCoordinates());
        }

        ent.Comp.ClientStopped = true;
        if (_net.IsServer)
        {
            _deferredPhysics.TryQueueStopThrow(ent.Owner);
            RemCompDeferred<XenoGorillaDashingComponent>(ent.Owner);
        }
        else
        {
            _deferredPhysics.TryQueueStopThrow(ent.Owner);
        }
    }

    private void OnSweep(Entity<XenoGorillaComponent> ent, ref XenoGorillaSweepEvent args)
    {
        if (args.Handled || !_rmcActions.TryUseAction(args))
            return;

        args.Handled = true;
        if (!_net.IsServer)
            return;

        ent.Comp.Sweeping = !ent.Comp.Sweeping;
        _actions.SetToggled(args.Action.Owner, ent.Comp.Sweeping);
        Dirty(ent);
    }

    private void OnAttackRate(Entity<XenoGorillaComponent> ent, ref GetMeleeAttackRateEvent args)
    {
        if (ent.Comp.Sweeping && args.User == ent.Owner && args.Weapon == ent.Owner)
            args.Rate = MathF.Max(0.1f, args.Rate - ent.Comp.SweepRatePenalty);
    }

    private void OnGorillaMeleeHit(Entity<XenoGorillaComponent> ent, ref MeleeHitEvent args)
    {
        if (!args.IsHit || args.User != ent.Owner || !RageActive(ent.Comp))
            return;

        args.BonusDamage += args.BaseDamage * (ent.Comp.RageDamageMultiplier - 1f);
    }

    public void DoSweep(EntityUid uid, XenoGorillaComponent comp, MapCoordinates aim, DamageSpecifier damage)
    {
        if (!_net.IsServer || !comp.Sweeping)
            return;

        var origin = _transform.GetMapCoordinates(uid);
        var direction = aim.Position - origin.Position;
        if (aim.MapId != origin.MapId || direction.LengthSquared() <= 0.0001f)
            return;

        var forward = Vector2.Normalize(direction);
        var cosHalfAngle = MathF.Cos(comp.SweepAngle * MathF.PI / 360f);
        var radius = comp.SweepRadius + MathF.Max(comp.SweepReachPadding, 0f);
        _audio.PlayPvs(comp.SweepSwingSound, uid);
        foreach (var mob in NearbyMobs(uid, radius))
        {
            var target = mob.Owner;
            if (!CanHit(uid, target))
                continue;

            var position = _transform.GetMapCoordinates(target);
            var offset = position.Position - origin.Position;
            var distanceSquared = offset.LengthSquared();
            if (position.MapId != origin.MapId ||
                distanceSquared <= 0.0001f || distanceSquared > radius * radius ||
                Vector2.Dot(forward, Vector2.Normalize(offset)) < cosHalfAngle ||
                !_interaction.InRangeUnobstructed(uid, target, range: radius))
                continue;

            DealDamage(uid, target, damage);
            if (IsGorillaEntityGone(target))
                continue;

            _audio.PlayPvs(comp.SweepHitSound, target);
            SpawnAttachedTo(comp.SweepHitEffect, target.ToCoordinates());
        }
    }

    private void KnockDown(Entity<XenoGorillaComponent> ent, EntityUid target, TimeSpan? duration = null)
        => _stun.TryParalyze(target,
            _xeno.TryApplyXenoDebuffMultiplier(target, duration ?? ent.Comp.KnockdownTime), true);

    private void DealDamage(EntityUid user, EntityUid target, DamageSpecifier damage)
    {
        damage = ModifyDamage(target, user, damage);
        // Gorilla: the shared Xeno slash multiplier is the only Xeno damage multiplier available here;
        // SlamDamage and DashDamage retain this established behavior even when configured as Blunt damage.
        _damage.TryChangeDamage(target, _xeno.TryApplyXenoSlashDamageMultiplier(target, damage),
            origin: user, tool: user);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<XenoGorillaDashingComponent>();
        while (query.MoveNext(out var uid, out var dashing))
        {
            if (dashing.ClientStopped || dashing.Hit || now < dashing.EndAt)
                continue;

            StopDash((uid, dashing), !dashing.Hit);
        }

        var dashQuery = EntityQueryEnumerator<XenoGorillaDashingComponent, XenoGorillaComponent>();
        while (dashQuery.MoveNext(out var uid, out var dashing, out var gorilla))
        {
            // EndAt is handled by the shared loop above; this query continues movement for active dashes only.
            if (dashing.ClientStopped || dashing.Hit || now >= dashing.EndAt)
                continue;

            if (_net.IsServer && !_mobState.IsAlive(uid))
            {
                StopDash((uid, dashing), true);
                continue;
            }

            var position = _transform.GetMapCoordinates(uid);
            var travelled = Vector2.Dot(position.Position - dashing.Origin.Position, dashing.Direction);
            if (position.MapId != dashing.Origin.MapId || travelled >= dashing.Distance)
            {
                StopDash((uid, dashing), !dashing.Hit);
                continue;
            }

            dashing.CurrentSpeed = MathF.Min(gorilla.DashMaxSpeed,
                dashing.CurrentSpeed + gorilla.DashAcceleration * frameTime);

            // Sweep the step segment so fast dashes do not tunnel past moving Marines.
            // The client only predicts movement and waits for the server's authoritative hit/removal.
            if (_net.IsServer &&
                TryFindDashTarget(uid, position, dashing.Direction, dashing.CurrentSpeed * frameTime, out var target))
            {
                HandleDashHit((uid, dashing), target);
                continue;
            }

            if (TryComp(uid, out PhysicsComponent? physics))
                _physics.SetLinearVelocity(uid, dashing.Direction * dashing.CurrentSpeed, body: physics);
        }

        if (!_net.IsServer)
            return;

        now = _timing.CurTime;
        var immuneQuery = EntityQueryEnumerator<XenoGorillaGrabImmuneComponent>();
        while (immuneQuery.MoveNext(out var immuneUid, out var immune))
        {
            if (now >= immune.ExpiresAt)
                RemComp<XenoGorillaGrabImmuneComponent>(immuneUid);
        }

        var lostHeld = new List<EntityUid>();
        var heldQuery = EntityQueryEnumerator<XenoGorillaComponent, XenoGorillaHeldComponent>();
        while (heldQuery.MoveNext(out var heldUid, out _, out var held))
        {
            if (IsGorillaEntityGone(held.Held))
            {
                lostHeld.Add(heldUid);
                continue;
            }

            if (held.InHand)
            {
                if (!TryComp(heldUid, out HandsComponent? hands) || !_hands.IsHolding((heldUid, hands), held.Held, out _))
                    lostHeld.Add(heldUid);
                continue;
            }

            if (held.IsMarine)
            {
                var heldXform = Transform(held.Held);
                if (heldXform.ParentUid != heldUid)
                {
                    lostHeld.Add(heldUid);
                    continue;
                }

                if (heldXform.LocalPosition.LengthSquared() > 0.0001f)
                    _transform.SetLocalPosition(held.Held, Vector2.Zero);

                if (held.EscapeAt != default && now >= held.EscapeAt)
                    lostHeld.Add(heldUid);
                continue;
            }

            var gorillaCoords = _transform.GetMapCoordinates(heldUid);
            _transform.SetMapCoordinates(held.Held,
                new MapCoordinates(gorillaCoords.Position + new Vector2(0f, -0.1f), gorillaCoords.MapId));
        }

        foreach (var lost in lostHeld)
        {
            DropHeld(lost);
        }

        var comboQuery = EntityQueryEnumerator<XenoGorillaDashComboComponent>();
        while (comboQuery.MoveNext(out var comboUid, out var combo))
        {
            if (now >= combo.ExpiresAt)
                RemComp<XenoGorillaDashComboComponent>(comboUid);
        }

        var gorillaQuery = EntityQueryEnumerator<XenoGorillaComponent>();
        while (gorillaQuery.MoveNext(out var uid, out var comp))
        {
            if (comp.Enraged && now >= comp.RageEndsAt)
            {
                comp.Enraged = false;
                _shield.RemoveShield(uid, XenoShieldSystem.ShieldType.Gorilla);
                comp.PostRageSpeedActive = true;
                comp.PostRageSpeedEndsAt = now + comp.PostRageSpeedDuration;
                _audio.PlayPvs(comp.RageEndSound, uid);
                SpawnAttachedTo(comp.RageEndEffect, uid.ToCoordinates());
                Dirty(uid, comp);
                _movement.RefreshMovementSpeedModifiers(uid);
            }

            if (comp.PostRageSpeedActive && now >= comp.PostRageSpeedEndsAt)
            {
                comp.PostRageSpeedActive = false;
                Dirty(uid, comp);
                _movement.RefreshMovementSpeedModifiers(uid);
            }

        }
    }

    private void OnGetHeldMeleeWeapon(EntityUid uid, XenoGorillaHeldComponent held, GetMeleeWeaponEvent args)
    {
        if (args.Handled)
            return;

        args.Weapon = uid;
        args.Handled = true;
    }

    private void OnHeldStandAttempt(Entity<XenoGorillaHeldItemComponent> ent, ref StandAttemptEvent args)
    {
        if (ent.Comp.Holder.IsValid() && ent.Comp.InHand == false)
            args.Cancel();
    }

    private void OnHeldCanMove(Entity<XenoGorillaHeldItemComponent> ent, ref UpdateCanMoveEvent args)
    {
        if (ent.Comp.Holder.IsValid() && ent.Comp.InHand == false)
            args.Cancel();
    }

    private void OnBeforeMeleeAttack(Entity<XenoGorillaComponent> ent, ref BeforeMeleeAttackEvent args)
    {
        if (!TryComp(ent.Owner, out XenoGorillaHeldComponent? held))
            return;

        if (_net.IsClient)
        {
            if (args.Attack is LightAttackEvent)
                args.Handled = true;
            return;
        }

        if (ent.Comp.Throwing)
        {
            args.Handled = true;
            return;
        }

        if (args.Attack is not LightAttackEvent light ||
            !TryComp(args.WeaponUid, out MeleeWeaponComponent? weapon))
            return;

        ent.Comp.ThrowAim = _transform.ToMapCoordinates(GetCoordinates(light.Coordinates));
        ent.Comp.ThrowTarget = held.Held;
        ent.Comp.Throwing = true;
        var windupPenalty = held.IsMarine ? ent.Comp.MarineWeightWindupPenalty : ent.Comp.WeightWindupPenalty;
        var windup = ent.Comp.ThrowWindup *
                     (1f + windupPenalty * GetWeightFactor(ent.Comp, held));
        var doAfter = new DoAfterArgs(EntityManager, ent.Owner, windup,
            new XenoGorillaThrowDoAfter(), ent.Owner)
        {
            BreakOnMove = false,
            RequireCanInteract = false,
            DuplicateCondition = DuplicateConditions.SameEvent,
            BlockDuplicate = false,
            CancelDuplicate = false,
            ForceVisible = true,
        };
        if (_doAfter.TryStartDoAfter(doAfter))
            args.Handled = true;
        else
        {
            ent.Comp.Throwing = false;
            ent.Comp.ThrowTarget = null;
        }
    }

    private void OnThrowDoAfter(Entity<XenoGorillaComponent> ent, ref XenoGorillaThrowDoAfter args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        if (!_net.IsServer)
            return;

        ent.Comp.Throwing = false;
        var pendingTarget = ent.Comp.ThrowTarget;
        ent.Comp.ThrowTarget = null;
        if (args.Cancelled)
            return;

        var uid = ent.Owner;
        if (pendingTarget == null || !TryComp(uid, out XenoGorillaHeldComponent? held))
            return;

        if (held.Held != pendingTarget)
            return;

        if (!_mobState.IsAlive(uid) || HasComp<StunnedComponent>(uid) || HasComp<XenoRestingComponent>(uid) ||
            !Exists(held.Held) || TerminatingOrDeleted(held.Held))
        {
            DropHeld(uid);
            return;
        }

        var aim = ent.Comp.ThrowAim;
        var origin = _transform.GetMapCoordinates(uid);
        var direction = aim.Position - origin.Position;
        if (aim.MapId != origin.MapId || direction.LengthSquared() < 0.0001f)
        {
            DropHeld(uid);
            return;
        }

        var rage = RageActive(ent.Comp);
        var multiplier = rage ? ent.Comp.RageThrowMultiplier : 1f;
        var target = held.Held;
        var isMarine = held.IsMarine;
        var isSmallDrone = held.IsSmallDrone;
        var isBoulder = held.IsBoulder;
        if (!CanThrowTarget(target))
        {
            DropHeld(uid);
            return;
        }

        var maxRange = isMarine
            ? rage ? ent.Comp.RageMarineThrowRange : ent.Comp.MarineThrowRange
            : ent.Comp.ThrowRange * multiplier;
        var distance = Math.Clamp(direction.Length(), ent.Comp.ThrowMinRange, maxRange);
        direction = Vector2.Normalize(direction) * distance;
        var weightFactor = GetWeightFactor(ent.Comp, held);
        if (!TryComp(uid, out XenoPlasmaComponent? plasma) ||
            !_plasma.TryRemovePlasmaPopup((uid, plasma), ent.Comp.ThrowPlasmaCost))
        {
            DropHeld(uid);
            return;
        }

        if (!DropHeld(uid, standMarine: false, breakBoulder: false))
        {
            _plasma.RegenPlasma((uid, plasma), ent.Comp.ThrowPlasmaCost);
            return;
        }

        _throwing.TryThrow(target, direction, ent.Comp.ThrowSpeed * multiplier,
            user: uid, pushbackRatio: 0f, recoil: false, compensateFriction: true,
            playSound: false, doSpin: !isMarine);

        // TryThrow returns void; roll back the grab/plasma and skip the marker/cooldown if it did not start.
        if (!TryComp<ThrownItemComponent>(target, out var thrownItem))
        {
            if (!IsGorillaEntityGone(target) && _mobState.IsAlive(uid) &&
                Grab(ent, target, marine: isMarine, boulder: isBoulder, isSmallDrone: isSmallDrone))
                _plasma.RegenPlasma((uid, plasma), ent.Comp.ThrowPlasmaCost);
            return;
        }

        if (isMarine)
        {
            _stun.TryParalyze(target, ent.Comp.MarineThrowKnockdownTime, true);
            _standing.Down(target, changeCollision: true);
            _actionBlocker.UpdateCanMove(target);
        }

        var thrown = EnsureComp<XenoGorillaThrownComponent>(target);
        thrown.GorillaOwner = uid;
        thrown.IsMarine = isMarine;
        thrown.IsSmallDrone = isSmallDrone;
        thrown.Hit = false;
        thrown.LandProcessed = false;
        Dirty(target, thrown);
        _audio.PlayPvs(ent.Comp.ThrowSound, uid);

        if (isSmallDrone && thrownItem.LandTime is { } landTime)
        {
            var stunTime = landTime - _timing.CurTime;
            if (stunTime > TimeSpan.Zero)
                _stun.TryParalyze(target, stunTime, true);
        }

        if (TryComp(uid, out MeleeWeaponComponent? weapon))
        {
            var cooldown = TryComp(target, out XenoGorillaThrowableComponent? throwable) && throwable.ThrowCooldown is { } itemCooldown
                ? itemCooldown
                : ent.Comp.DefaultThrowable.ThrowCooldown;
            var cooldownPenalty = isMarine ? ent.Comp.MarineWeightCooldownPenalty : ent.Comp.WeightCooldownPenalty;
            cooldown *= 1f + cooldownPenalty * weightFactor;
            weapon.NextAttack = _timing.CurTime + cooldown;
            DirtyField(uid, weapon, nameof(MeleeWeaponComponent.NextAttack));
            var userCooldown = EnsureComp<RMCMeleeUserCooldownComponent>(uid);
            userCooldown.NextAttack = weapon.NextAttack;
            Dirty(uid, userCooldown);
        }
    }

    private bool CanThrowTarget(EntityUid target)
    {
        if (IsGorillaEntityGone(target) || !TryComp(target, out PhysicsComponent? physics))
            return false;

        if ((physics.BodyType & (BodyType.Dynamic | BodyType.KinematicController)) == 0)
            return false;

        return !TryComp(target, out Content.Shared.Projectiles.ProjectileComponent? projectile) ||
               projectile.OnlyCollideWhenShot;
    }

    private bool CanRockPull(EntityUid uid)
    {
        if (IsGorillaEntityGone(uid) || !_mobState.IsAlive(uid) ||
            !_actionBlocker.CanConsciouslyPerformAction(uid) ||
            HasComp<XenoGorillaHeldComponent>(uid) ||
            HasComp<XenoGorillaDashingComponent>(uid) ||
            HasComp<XenoRestingComponent>(uid))
            return false;

        var gridUid = _transform.GetGrid(uid);
        if (gridUid is not { } grid || !TryComp(grid, out MapGridComponent? mapGrid))
            return false;

        var tile = _maps.GetTileRef(grid, mapGrid, Transform(uid).Coordinates);
        return !_turf.IsSpace(tile) && !_turf.IsTileBlocked(tile, CollisionGroup.Impassable);
    }

    private void OnRockPull(Entity<XenoGorillaComponent> ent, ref XenoGorillaRockPullEvent args)
    {
        if (args.Handled || !CanRockPull(ent.Owner))
            return;

        if (!_rmcActions.TryUseAction(args))
            return;

        args.Handled = true;

        var delay = RageActive(ent.Comp) ? ent.Comp.RockPullRageDelay : ent.Comp.RockPullDelay;
        var doAfter = new DoAfterArgs(EntityManager, ent.Owner, delay, new XenoGorillaRockPullDoAfter(), ent.Owner)
        {
            BreakOnMove = true,
            RequireCanInteract = false,
            DuplicateCondition = DuplicateConditions.SameEvent,
            BlockDuplicate = false,
            CancelDuplicate = true,
            ForceVisible = true,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            return;

        _actions.SetUseDelay(args.Action.AsNullable(), RageActive(ent.Comp)
            ? ent.Comp.RockPullRageCooldown
            : ent.Comp.RockPullCooldown);
        _audio.PlayPredicted(ent.Comp.RockPullStartSound, ent.Owner, ent.Owner);
    }

    private void OnRockPullDoAfter(Entity<XenoGorillaComponent> ent, ref XenoGorillaRockPullDoAfter args)
    {
        if (args.Handled || args.Cancelled)
            return;

        args.Handled = true;
        if (!_net.IsServer || !CanRockPull(ent.Owner))
            return;

        _audio.PlayPvs(ent.Comp.RockPullFinishSound, ent.Owner);
        var spawnCoordinates = _transform.GetMoverCoordinates(ent.Owner);
        var boulder = SpawnAtPosition(ent.Comp.RockPrototype, spawnCoordinates);
        if (RageActive(ent.Comp))
            _scaleVisuals.SetSpriteScale(boulder, new Vector2(1.25f, 1.25f));

        if (!Grab(ent, boulder, boulder: true))
            QueueDel(boulder);
    }
}
