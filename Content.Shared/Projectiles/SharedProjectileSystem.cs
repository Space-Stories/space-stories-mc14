using System.Numerics;
using Content.Shared._RMC14.Emplacements;
using Content.Shared._RMC14.Projectiles.Penetration;
using Content.Shared._RMC14.Weapons.Ranged.Prediction;
using Content.Shared._RMC14.Weapons.Ranged;
using Content.Shared._RMC14.Xenonids.Damage;
using Content.Shared._RMC14.Xenonids.Projectile;
using Content.Shared._Stories.ZLevels.Core;
using Content.Shared._Stories.ZLevels.Core.EntitySystems;
using Content.Shared.Administration.Logs;
using Content.Shared.Camera;
using Content.Shared.Damage;
using Content.Shared.Database;
using Content.Shared.Destructible;
using Content.Shared.DoAfter;
using Content.Shared.Effects;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.GameStates;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Serialization;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Shared.Projectiles;

public abstract partial class SharedProjectileSystem : EntitySystem
{
    public const string ProjectileFixture = "projectile";

    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDestructibleSystem _destructible = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    // RMC14
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private IGameTiming _timing = default!;
    // RMC14
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ISharedAdminLogManager _adminLogger = default!;
    [Dependency] private SharedColorFlashEffectSystem _color = default!;
    [Dependency] private DamageableSystem _damageableSystem = default!;
    [Dependency] private SharedGunSystem _guns = default!;
    [Dependency] private SharedCameraRecoilSystem _sharedCameraRecoil = default!;
    [Dependency] private SharedZLevelsSystem _zLevels = default!; // Stories-ZLevels

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ProjectileComponent, StartCollideEvent>(OnStartCollide);
        SubscribeLocalEvent<ProjectileComponent, PreventCollideEvent>(PreventCollision);
        SubscribeLocalEvent<EmbeddableProjectileComponent, ProjectileHitEvent>(OnEmbedProjectileHit);
        SubscribeLocalEvent<EmbeddableProjectileComponent, ThrowDoHitEvent>(OnEmbedThrowDoHit);
        SubscribeLocalEvent<EmbeddableProjectileComponent, ActivateInWorldEvent>(OnEmbedActivate);
        SubscribeLocalEvent<EmbeddableProjectileComponent, RemoveEmbeddedProjectileEvent>(OnEmbedRemove);
        SubscribeLocalEvent<EmbeddableProjectileComponent, ComponentShutdown>(OnEmbeddableCompShutdown);

        SubscribeLocalEvent<EmbeddedContainerComponent, EntityTerminatingEvent>(OnEmbeddableTermination);
        // Stories-Projectiles-Start
        SubscribeLocalEvent<ProjectileComponent, ComponentGetState>(OnProjectileGetState);
        SubscribeLocalEvent<ProjectileComponent, ComponentHandleState>(OnProjectileHandleState);
        // Stories-Projectiles-End
    }

    // Stories-Projectiles-Start
    private void OnProjectileGetState(Entity<ProjectileComponent> ent, ref ComponentGetState args)
    {
        var comp = ent.Comp;
        args.State = new ProjectileComponentState
        {
            Angle = comp.Angle,
            Shooter = TryGetNetEntity(comp.Shooter, out var shooter) ? shooter : null,
            Weapon = TryGetNetEntity(comp.Weapon, out var weapon) ? weapon : null,
            IgnoreShooter = comp.IgnoreShooter,
            ProjectileSpent = comp.ProjectileSpent,
            MaxFixedRange = comp.MaxFixedRange,
            QueueDeletion = comp.QueueDeletion,
        };
    }

    private void OnProjectileHandleState(Entity<ProjectileComponent> ent, ref ComponentHandleState args)
    {
        if (args.Current is not ProjectileComponentState state)
            return;

        var comp = ent.Comp;
        comp.Angle = state.Angle;
        comp.Shooter = EnsureEntity<ProjectileComponent>(state.Shooter, ent.Owner);
        comp.Weapon = EnsureEntity<ProjectileComponent>(state.Weapon, ent.Owner);
        comp.IgnoreShooter = state.IgnoreShooter;
        comp.ProjectileSpent = state.ProjectileSpent;
        comp.MaxFixedRange = state.MaxFixedRange;
        comp.QueueDeletion = state.QueueDeletion;
    }
    // Stories-Projectiles-End

    private void OnStartCollide(EntityUid uid, ProjectileComponent component, ref StartCollideEvent args)
    {
        //RMC14
        // Do not process replayed predicted collisions while physics is rebuilding contacts
        // TODO RMC14: Remove this when RobustToolbox can safely handle projectile deletion during contact replay
        if (_net.IsClient && _timing.ApplyingState && args.OurBody.Predict)
            return;
        //RMC14

        // This is so entities that shouldn't get a collision are ignored.
        if (args.OurFixtureId != ProjectileFixture || !args.OtherFixture.Hard
            || component.ProjectileSpent || component is { Weapon: null, OnlyCollideWhenShot: true })
            return;

        ProjectileCollide((uid, component, args.OurBody), args.OtherEntity);
    }

    public void ProjectileCollide(Entity<ProjectileComponent, PhysicsComponent> projectile, EntityUid target, bool predicted = false)
    {
        var (uid, component, ourBody) = projectile;
        if (projectile.Comp1.ProjectileSpent)
        {
            if (_net.IsServer && component.DeleteOnCollide)
            {
                if (component.QueueDeletion)
                    QueueDel(uid);
                else
                    Del(uid);
            }

            return;
        }

        // it's here so this check is only done once before possible hit
        var attemptEv = new ProjectileReflectAttemptEvent(uid, component, false);
        RaiseLocalEvent(target, ref attemptEv);
        if (attemptEv.Cancelled)
        {
            SetShooter(uid, component, target);
            return;
        }

        var ev = new ProjectileHitEvent(component.Damage * _damageableSystem.UniversalProjectileDamageModifier, target, component.Shooter);
        RaiseLocalEvent(uid, ref ev);
        if (ev.Handled)
            return;

        var coordinates = Transform(projectile).Coordinates;
        var otherName = ToPrettyString(target);
        var modifiedDamage = _net.IsServer
            ? _damageableSystem.TryChangeDamage(target,
                ev.Damage,
                component.IgnoreResistances,
                origin: component.Shooter,
                tool: uid)
            : new DamageSpecifier(ev.Damage);
        var deleted = Deleted(target);

        // RMC14 this is already done on the server in TryChangeDamage.
        if (_net.IsClient)
        {
            var modifyEvent = new DamageModifyEvent(ev.Damage, component.Shooter, uid);
            RaiseLocalEvent(target, modifyEvent);
            modifiedDamage = modifyEvent.Damage;
        }

        var popupEv = new ProjectileDamageDealtEvent(component.Shooter, modifiedDamage);
            RaiseLocalEvent(target, ref popupEv);
        //

        // Stories-ZLevels-Start
        var isCrossZ = false;
        var shooterEntity = component.Shooter ?? (TryComp(projectile, out PredictedProjectileServerComponent? sp) ? sp.Shooter?.AttachedEntity : null);
        if (shooterEntity != null && Exists(shooterEntity.Value))
        {
            var sMap = Transform(shooterEntity.Value).MapID;
            var tMap = _transform.GetMapId(coordinates);
            if (sMap != tMap && sMap != MapId.Nullspace && tMap != MapId.Nullspace && _zLevels.AreInSameNetwork(sMap, tMap))
            {
                isCrossZ = true;
            }
        }

        var filter = isCrossZ
            ? StoriesFilter.ZPvs(target, EntityManager)
            : Filter.Pvs(coordinates, entityMan: EntityManager);
        // Stories-ZLevels-End

        if (_guns.GunPrediction)
        {
            // TODO RMC14 clean this up once gun prediction is using new lag compensation
            if (TryComp(projectile, out PredictedProjectileServerComponent? serverProjectile) &&
                serverProjectile.Shooter is { } shooter)
            {
                filter = filter.RemovePlayer(shooter);
            }

            if (_net.IsServer &&
                TryComp(projectile, out XenoProjectileShotComponent? shot) &&
                shot.Shooter is { } xenoShooter)
            {
                filter = filter.RemovePlayer(xenoShooter);
            }
        }

        if (modifiedDamage is not null && (EntityManager.EntityExists(component.Shooter) || EntityManager.EntityExists(component.Weapon)))
        {
            if (modifiedDamage.AnyPositive() && !deleted)
            {
                _color.RaiseEffect(Color.Red, new List<EntityUid> { target }, filter);
            }

            var shooterOrWeapon = EntityManager.EntityExists(component.Shooter) ? component.Shooter!.Value : component.Weapon!.Value;

            _adminLogger.Add(LogType.BulletHit,
                HasComp<ActorComponent>(target) ? LogImpact.Medium : LogImpact.Low,
                $"Projectile {ToPrettyString(uid):projectile} shot by {ToPrettyString(shooterOrWeapon):source} hit {otherName:target} and dealt {modifiedDamage.GetTotal():damage} damage");
        }

        // TODO RMC14 move destructible to shared
        // If penetration is to be considered, we need to do some checks to see if the projectile should stop.
        // if (modifiedDamage is not null && component.PenetrationThreshold != 0)
        // {
        //     // If a damage type is required, stop the bullet if the hit entity doesn't have that type.
        //     if (component.PenetrationDamageTypeRequirement != null)
        //     {
        //         var stopPenetration = false;
        //         foreach (var requiredDamageType in component.PenetrationDamageTypeRequirement)
        //         {
        //             if (!modifiedDamage.DamageDict.Keys.Contains(requiredDamageType))
        //             {
        //                 stopPenetration = true;
        //                 break;
        //             }
        //         }
        //         if (stopPenetration)
        //             component.ProjectileSpent = true;
        //     }
        //
        //     var damageRequired = _destructible.DestroyedAt(target);
        //     // If the object won't be destroyed, it "tanks" the penetration hit.
        //     if (modifiedDamage.GetTotal() < damageRequired)
        //     {
        //         component.ProjectileSpent = true;
        //     }
        //
        //     if (!component.ProjectileSpent)
        //     {
        //         component.PenetrationAmount += damageRequired;
        //         // The projectile has dealt enough damage to be spent.
        //         if (component.PenetrationAmount >= component.PenetrationThreshold)
        //         {
        //             component.ProjectileSpent = true;
        //         }
        //     }
        // }
        // else
        // {
        //     component.ProjectileSpent = true;
        // }

        if (!deleted && filter.Count > 0)
        {
            _guns.PlayImpactSound(target, modifiedDamage, component.SoundHit, component.ForceSound, filter, projectile);

            // if (!ourBody.LinearVelocity.IsLengthZero())
            // {
            //     var direction = ourBody.LinearVelocity.Normalized();
            //     if (!float.IsNaN(direction.X))
            //         _sharedCameraRecoil.KickCamera(target, direction);
            // }
        }

        component.ProjectileSpent = true;
        Dirty(uid, component);

        // RMC14
        var additionalHits = new AfterProjectileHitEvent(projectile, target);
        RaiseLocalEvent(uid, ref additionalHits);

        if ((_net.IsServer || IsClientSide(uid)) && component.ImpactEffect != null)
        {
            var impactEffectEv = new ImpactEffectEvent(component.ImpactEffect, GetNetCoordinates(coordinates));
            if (_net.IsServer)
                RaiseNetworkEvent(impactEffectEv, filter);
            else
                RaiseLocalEvent(impactEffectEv);
        }

        if (!predicted && component.DeleteOnCollide && (_net.IsServer || IsClientSide(uid)))
        {
            if (component.QueueDeletion)
                QueueDel(uid);
            else
                Del(uid);
        }

        else if (_net.IsServer && component.DeleteOnCollide)
        {
            var predictedComp = EnsureComp<PredictedProjectileHitComponent>(uid);
            predictedComp.Origin = _transform.GetMoverCoordinates(coordinates);

            var targetCoords = _transform.GetMoverCoordinates(target);
            if (predictedComp.Origin.TryDistance(EntityManager, _transform, targetCoords, out var distance))
                predictedComp.Distance = distance;

            Dirty(uid, predictedComp);
        }
    }

    private void OnEmbedActivate(Entity<EmbeddableProjectileComponent> embeddable, ref ActivateInWorldEvent args)
    {
        // Unremovable embeddables moment
        if (embeddable.Comp.RemovalTime == null)
            return;

        if (args.Handled || !args.Complex || !TryComp<PhysicsComponent>(embeddable, out var physics) ||
            physics.BodyType != BodyType.Static)
            return;

        args.Handled = true;

        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager,
            args.User,
            embeddable.Comp.RemovalTime.Value,
            new RemoveEmbeddedProjectileEvent(),
            eventTarget: embeddable,
            target: embeddable));
    }

    private void OnEmbedRemove(Entity<EmbeddableProjectileComponent> embeddable, ref RemoveEmbeddedProjectileEvent args)
    {
        if (args.Cancelled)
            return;

        EmbedDetach(embeddable, embeddable.Comp, args.User);

        // try place it in the user's hand
        _hands.TryPickupAnyHand(args.User, embeddable);
    }

    private void OnEmbeddableCompShutdown(Entity<EmbeddableProjectileComponent> embeddable, ref ComponentShutdown arg)
    {
        EmbedDetach(embeddable, embeddable.Comp);
    }

    private void OnEmbedThrowDoHit(Entity<EmbeddableProjectileComponent> embeddable, ref ThrowDoHitEvent args)
    {
        if (!embeddable.Comp.EmbedOnThrow)
            return;

        EmbedAttach(embeddable, args.Target, null, embeddable.Comp);
    }

    private void OnEmbedProjectileHit(Entity<EmbeddableProjectileComponent> embeddable, ref ProjectileHitEvent args)
    {
        EmbedAttach(embeddable, args.Target, args.Shooter, embeddable.Comp);

        // Raise a specific event for projectiles.
        if (TryComp(embeddable, out ProjectileComponent? projectile) &&
            projectile.Shooter is { } shooter &&
            projectile.Weapon is { } weapon)
        {
            var ev = new ProjectileEmbedEvent(shooter, weapon, args.Target);
            RaiseLocalEvent(embeddable, ref ev);
        }
    }

    private void EmbedAttach(EntityUid uid, EntityUid target, EntityUid? user, EmbeddableProjectileComponent component)
    {
        TryComp<PhysicsComponent>(uid, out var physics);
        _physics.SetLinearVelocity(uid, Vector2.Zero, body: physics);
        _physics.SetBodyType(uid, BodyType.Static, body: physics);
        var xform = Transform(uid);
        _transform.SetParent(uid, xform, target);

        if (component.Offset != Vector2.Zero)
        {
            var rotation = xform.LocalRotation;
            if (TryComp<ThrowingAngleComponent>(uid, out var throwingAngleComp))
                rotation += throwingAngleComp.Angle;
            _transform.SetLocalPosition(uid, xform.LocalPosition + rotation.RotateVec(component.Offset), xform);
        }

        _audio.PlayPredicted(component.Sound, uid, null);
        component.EmbeddedIntoUid = target;
        var ev = new EmbedEvent(user, target);
        RaiseLocalEvent(uid, ref ev);
        Dirty(uid, component);

        EnsureComp<EmbeddedContainerComponent>(target, out var embeddedContainer);

        //Assert that this entity not embed
        DebugTools.AssertEqual(embeddedContainer.EmbeddedObjects.Contains(uid), false);

        embeddedContainer.EmbeddedObjects.Add(uid);
    }

    public void EmbedDetach(EntityUid uid, EmbeddableProjectileComponent? component, EntityUid? user = null)
    {
        if (!Resolve(uid, ref component))
            return;

        if (component.EmbeddedIntoUid is not null)
        {
            if (TryComp<EmbeddedContainerComponent>(component.EmbeddedIntoUid.Value, out var embeddedContainer))
            {
                embeddedContainer.EmbeddedObjects.Remove(uid);
                Dirty(component.EmbeddedIntoUid.Value, embeddedContainer);
                if (embeddedContainer.EmbeddedObjects.Count == 0)
                    RemCompDeferred<EmbeddedContainerComponent>(component.EmbeddedIntoUid.Value);
            }
        }

        if (component.DeleteOnRemove && _net.IsServer)
        {
            QueueDel(uid);
            return;
        }

        var xform = Transform(uid);
        if (TerminatingOrDeleted(xform.GridUid) && TerminatingOrDeleted(xform.MapUid))
            return;
        TryComp<PhysicsComponent>(uid, out var physics);
        _physics.SetBodyType(uid, BodyType.Dynamic, body: physics, xform: xform);
        _transform.AttachToGridOrMap(uid, xform);
        component.EmbeddedIntoUid = null;
        Dirty(uid, component);

        // Reset whether the projectile has damaged anything if it successfully was removed
        if (TryComp<ProjectileComponent>(uid, out var projectile))
        {
            projectile.Shooter = null;
            projectile.Weapon = null;
            projectile.ProjectileSpent = false;

            Dirty(uid, projectile);
        }

        if (user != null)
        {
            // Land it just coz uhhh yeah
            var landEv = new LandEvent(user, true);
            RaiseLocalEvent(uid, ref landEv);
        }

        _physics.WakeBody(uid, body: physics);
    }

    private void OnEmbeddableTermination(Entity<EmbeddedContainerComponent> container, ref EntityTerminatingEvent args)
    {
        DetachAllEmbedded(container);
    }

    public void DetachAllEmbedded(Entity<EmbeddedContainerComponent> container)
    {
        foreach (var embedded in container.Comp.EmbeddedObjects)
        {
            if (!TryComp<EmbeddableProjectileComponent>(embedded, out var embeddedComp))
                continue;

            EmbedDetach(embedded, embeddedComp);
        }
    }

    private void PreventCollision(EntityUid uid, ProjectileComponent component, ref PreventCollideEvent args)
    {
        if (component.IgnoreShooter && (args.OtherEntity == component.Shooter || args.OtherEntity == component.Weapon))
        {
            args.Cancelled = true;
            return;
        }

        // Stories-ProjectileCollision-Start
        if (component.Weapon is { } weapon && !TerminatingOrDeleted(weapon))
        {
            if (TryComp(weapon, out MountableWeaponComponent? mountable) &&
                mountable.MountedTo != null &&
                GetEntity(mountable.MountedTo.Value) == args.OtherEntity)
            {
                args.Cancelled = true;
                return;
            }

            var current = weapon;
            while (_container.TryGetContainingContainer((current, null), out var container))
            {
                if (args.OtherEntity == container.Owner)
                {
                    if (HasComp<WeaponMountComponent>(container.Owner) ||
                        HasComp<GunIgnoreContainerOwnerCollisionComponent>(weapon))
                    {
                        args.Cancelled = true;
                        return;
                    }
                }

                current = container.Owner;
            }
        }
        // Stories-ProjectileCollision-End
    }

    public void SetShooter(EntityUid id, ProjectileComponent component, EntityUid? shooterId = null)
    {
        if (component.Shooter == shooterId || shooterId == null)
            return;

        component.Shooter = shooterId;
        Dirty(id, component);
        // Stories-ZLevels-Start

        var ev = new ProjectileSetShooterEvent(shooterId.Value);
        RaiseLocalEvent(id, ref ev);
        // Stories-ZLevels-End
    }

    [Serializable, NetSerializable]
    private sealed partial class RemoveEmbeddedProjectileEvent : DoAfterEvent
    {
        public override DoAfterEvent Clone() => this;
    }
}
// Stories-ZLevels-Start

[ByRefEvent]
public record struct ProjectileSetShooterEvent(EntityUid Shooter);
// Stories-ZLevels-End

[Serializable, NetSerializable]
public sealed class ImpactEffectEvent : EntityEventArgs
{
    public string Prototype;
    public NetCoordinates Coordinates;

    public ImpactEffectEvent(string prototype, NetCoordinates coordinates)
    {
        Prototype = prototype;
        Coordinates = coordinates;
    }
}

/// <summary>
/// Raised when an entity is just about to be hit with a projectile but can reflect it
/// </summary>
[ByRefEvent]
public record struct ProjectileReflectAttemptEvent(EntityUid ProjUid, ProjectileComponent Component, bool Cancelled) : IInventoryRelayEvent
{
    public bool ParryChecked; // Stories-Parry
    SlotFlags IInventoryRelayEvent.TargetSlots => SlotFlags.WITHOUT_POCKET;
}

/// <summary>
/// Raised when a projectile hits an entity
/// </summary>
[ByRefEvent]
public record struct ProjectileHitEvent(DamageSpecifier Damage, EntityUid Target, EntityUid? Shooter = null, bool Handled = false);
