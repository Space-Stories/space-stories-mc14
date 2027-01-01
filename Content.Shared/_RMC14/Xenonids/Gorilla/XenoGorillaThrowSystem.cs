using Content.Shared._RMC14.Entrenching;
using Content.Shared._RMC14.Marines;
using Content.Shared.ActionBlocker;
using Content.Shared.Damage;
using Content.Shared.Mobs.Components;
using System.Numerics;
using Content.Shared.Throwing;
using Content.Shared._RMC14.BlurredVision;
using Content.Shared.Flash.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics;
using Robust.Shared.GameObjects;
using Content.Shared.Tag;
using Content.Shared.Standing;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared._RMC14.Xenonids.Gorilla;

public sealed partial class XenoGorillaSystem
{
    private void OnGorillaThrowHit(Entity<XenoGorillaThrownComponent> ent, ref ThrowDoHitEvent args)
    {
        // Gorilla: thrown entities pass through dead Marines and must not treat them as a hit.
        if (ent.Comp.Hit || !_net.IsServer || args.Target == ent.Comp.GorillaOwner ||
            (HasComp<MarineComponent>(args.Target) && _mobState.IsDead(args.Target)))
            return;

        ent.Comp.Hit = true;
        Dirty(ent);

        var thrownUid = ent.Owner;
        var targetUid = args.Target;
        var ownerUid = ent.Comp.GorillaOwner;
        var isMarine = ent.Comp.IsMarine;
        var isSmallDrone = ent.Comp.IsSmallDrone;
        Timer.Spawn(TimeSpan.Zero, () => ProcessGorillaThrowHit(thrownUid, targetUid, ownerUid, isMarine, isSmallDrone));
    }

    private void OnGorillaThrownPreventCollide(Entity<XenoGorillaThrownComponent> ent, ref PreventCollideEvent args)
    {
        if (args.Cancelled || !HasComp<MarineComponent>(args.OtherEntity) || !_mobState.IsDead(args.OtherEntity))
            return;

        args.Cancelled = true;
    }

    private void ProcessGorillaThrowHit(EntityUid thrown, EntityUid target, EntityUid owner, bool isMarine, bool isSmallDrone)
    {
        if (IsGorillaEntityGone(thrown))
            return;

        if (IsGorillaEntityGone(owner) || !TryComp(owner, out XenoGorillaComponent? gorilla))
        {
            if (Exists(thrown) && !TerminatingOrDeleted(thrown))
                RemCompDeferred<XenoGorillaThrownComponent>(thrown);
            return;
        }

        var hasThrowable = TryComp(thrown, out XenoGorillaThrowableComponent? throwable);
        var targetIsXeno = IsGorillaEntityGone(target) || HasComp<XenoComponent>(target);

        if (!targetIsXeno)
        {
            if ((hasThrowable && throwable!.PlayImpactSound) || gorilla.DefaultThrowable.PlayImpactSound)
                _audio.PlayPvs(gorilla.ThrowImpactSound, thrown);

            if (HasComp<MarineComponent>(target))
            {
                _audio.PlayPvs(gorilla.ThrowHitMarineSound, target);
                var damage = isMarine
                    ? isSmallDrone ? gorilla.SmallDroneProjectileDamage : gorilla.MarineProjectileDamage
                    : isSmallDrone ? gorilla.SmallDroneProjectileDamage : GetMarineDamage(thrown, gorilla);
                DealDamage(owner, target, damage);
                if (!IsGorillaEntityGone(target))
                {
                    _stun.TryParalyze(target, gorilla.MarineThrowKnockdownTime, true);
                    _standing.Down(target, changeCollision: true);
                    _actionBlocker.UpdateCanMove(target);
                    _dazed.TryDaze(target, gorilla.ConcussionDazeTime, true, stutter: true);
                    _deafness.TryDeafen(target, gorilla.ConcussionDeafTime, true);
                    _statusEffects.TryAddStatusEffect<RMCBlindedComponent>(target, "Blinded", gorilla.ConcussionBlurTime, true);
                    _statusEffects.TryAddStatusEffect<FlashedComponent>(target, "Flashed", gorilla.ConcussionFlashTime, true);
                    var direction = _transform.GetMapCoordinates(target).Position - _transform.GetMapCoordinates(thrown).Position;
                    if (direction.LengthSquared() > 0.0001f)
                    {
                        var distance = hasThrowable
                            ? throwable!.KnockbackDistance
                            : gorilla.DefaultThrowable.KnockbackDistance;
                        _throwing.TryThrow(target, Vector2.Normalize(direction) * distance, user: owner,
                            pushbackRatio: 0f, recoil: false, animated: false, playSound: false);
                    }
                }
            }
            else if (!HasComp<MobStateComponent>(target) && HasComp<DamageableComponent>(target))
            {
                _audio.PlayPvs(gorilla.ThrowHitStructureSound, target);
                var rage = RageActive(gorilla);
                var isWall = _tag.HasTag(target, WallTag);
                DamageSpecifier damage;
                var rageAlreadyApplied = false;

                if (isMarine)
                {
                    if (rage && gorilla.RageMarineProjectileStructureDamage.DamageDict.Count > 0)
                    {
                        damage = gorilla.RageMarineProjectileStructureDamage;
                        rageAlreadyApplied = true;
                    }
                    else
                        damage = gorilla.MarineProjectileStructureDamage;
                }
                else if (isSmallDrone)
                {
                    damage = gorilla.SmallDroneProjectileStructureDamage;
                }
                else if (hasThrowable)
                {
                    if (isWall && throwable!.WallDamage.DamageDict.Count > 0)
                        damage = throwable.WallDamage;
                    else if (rage && throwable!.RageStructureDamage.DamageDict.Count > 0)
                    {
                        damage = throwable.RageStructureDamage;
                        rageAlreadyApplied = true;
                    }
                    else
                        damage = throwable!.StructureDamage;
                }
                else
                {
                    if (rage && gorilla.DefaultThrowable.RageStructureDamage.DamageDict.Count > 0)
                    {
                        damage = gorilla.DefaultThrowable.RageStructureDamage;
                        rageAlreadyApplied = true;
                    }
                    else
                        damage = gorilla.DefaultThrowable.StructureDamage;
                }

                if (!rageAlreadyApplied)
                    damage = ModifyDamage(target, owner, damage);

                _damage.TryChangeDamage(target, damage, origin: owner, tool: thrown);
            }
        }

        if (IsGorillaEntityGone(thrown))
            return;

        if (hasThrowable && throwable!.SelfDamage.DamageDict.Count > 0 && HasComp<DamageableComponent>(thrown))
            _damage.TryChangeDamage(thrown, throwable.SelfDamage, origin: owner, tool: thrown);

        if (IsGorillaEntityGone(thrown))
            return;

        if (isSmallDrone && HasComp<DamageableComponent>(thrown))
        {
            _damage.TryChangeDamage(thrown, gorilla.SmallDroneImpactLethalDamage,
                ignoreResistances: true, origin: owner, tool: thrown);
        }

        if (IsGorillaEntityGone(thrown))
            return;

        if (!isMarine && !isSmallDrone)
        {
            if (hasThrowable && throwable!.DestroyOnHit)
            {
                _audio.PlayPvs(gorilla.ThrowDestroySound, thrown);
                QueueDel(thrown);
            }
            else if (!hasThrowable)
            {
                var impactEvent = new XenoGorillaThrowImpactEvent(thrown, owner);
                RaiseLocalEvent(thrown, ref impactEvent);
            }
        }

        // Keep XenoGorillaThrownComponent until landing/StopThrow so a surviving
        // non-destroyed throwable still receives land processing; Hit blocks further hits.
    }

    private void OnGorillaThrowLand(Entity<XenoGorillaThrownComponent> ent, ref LandEvent args)
    {
        if (_net.IsServer)
            ScheduleGorillaThrowLand(ent);
    }

    private void ScheduleGorillaThrowLand(Entity<XenoGorillaThrownComponent> ent)
    {
        if (!_net.IsServer || ent.Comp.LandProcessed)
            return;

        ent.Comp.LandProcessed = true;
        var landed = ent.Owner;
        var owner = ent.Comp.GorillaOwner;
        var isMarine = ent.Comp.IsMarine;
        var hit = ent.Comp.Hit;
        // Gorilla: StopThrowEvent can be raised from a physics sleep/solve callback, so land processing must be deferred.
        Timer.Spawn(TimeSpan.Zero, () => ProcessGorillaThrowLand(landed, owner, isMarine, hit));
    }

    private void ProcessGorillaThrowLand(EntityUid thrown, EntityUid owner, bool isMarine, bool hit)
    {
        if (IsGorillaEntityGone(thrown))
            return;

        if (IsGorillaEntityGone(owner) ||
            !TryComp(owner, out XenoGorillaComponent? gorilla))
        {
            RemCompDeferred<XenoGorillaThrownComponent>(thrown);
            return;
        }

        if (isMarine)
        {
            DealDamage(owner, thrown, gorilla.MarineProjectileLandDamage);
            if (IsGorillaEntityGone(thrown))
                return;

            _stun.TryParalyze(thrown, gorilla.MarineThrowKnockdownTime, true);
            _standing.Down(thrown, changeCollision: true);
            _actionBlocker.UpdateCanMove(thrown);
        }
        else if (TryComp(thrown, out XenoGorillaThrowableComponent? throwable))
        {
            if (throwable.LandSelfDamage.DamageDict.Count > 0 && HasComp<DamageableComponent>(thrown))
                _damage.TryChangeDamage(thrown, throwable.LandSelfDamage, origin: owner, tool: thrown);

            if (IsGorillaEntityGone(thrown))
                return;

            if (throwable.DestroyOnLand && !hit)
            {
                if (throwable.PlayImpactSound)
                    _audio.PlayPvs(gorilla.ThrowImpactSound, thrown);
                _audio.PlayPvs(gorilla.ThrowLandSound, thrown);
                _audio.PlayPvs(gorilla.ThrowDestroySound, thrown);
                QueueDel(thrown);
            }
            else if (hit && throwable.DestroyOnHit)
            {
                _audio.PlayPvs(gorilla.ThrowDestroySound, thrown);
                QueueDel(thrown);
            }
        }

        if (!IsGorillaEntityGone(thrown))
            RemCompDeferred<XenoGorillaThrownComponent>(thrown);
    }

    private void OnGorillaThrowStopped(Entity<XenoGorillaThrownComponent> ent, ref StopThrowEvent args)
    {
        if (_timing.ApplyingState)
            return;

        if (_net.IsServer)
            ScheduleGorillaThrowLand(ent);
    }

    private DamageSpecifier GetMarineDamage(EntityUid thrown, XenoGorillaComponent gorilla)
        => TryComp(thrown, out XenoGorillaThrowableComponent? throwable)
            ? throwable.MarineDamage
            : gorilla.DefaultThrowable.MarineDamage;
}
