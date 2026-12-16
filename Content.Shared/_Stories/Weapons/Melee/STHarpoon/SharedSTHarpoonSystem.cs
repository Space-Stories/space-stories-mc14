using Content.Shared._RMC14.Slow;
using Content.Shared.Movement.Systems;
using Content.Shared.Projectiles;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._Stories.Weapons.Melee.STHarpoon;

/// <summary>
/// Handles STHarpoon hit events and applies slow effect for 7 seconds.
/// </summary>
public sealed class SharedSTHarpoonSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly INetManager _net = default!;
    [Dependency] private readonly RMCSlowSystem _slow = default!;
    [Dependency] private readonly MovementSpeedModifierSystem _speed = default!;

    private static readonly TimeSpan SlowDuration = TimeSpan.FromSeconds(7);

    public override void Initialize()
    {
        SubscribeLocalEvent<STHarpoonComponent, MeleeHitEvent>(OnMeleeHit);
        SubscribeLocalEvent<STHarpoonComponent, ProjectileHitEvent>(OnProjectileHit);

        SubscribeLocalEvent<STHarpoonSlowComponent, ComponentShutdown>(OnSlowComponentShutdown);
        SubscribeLocalEvent<STHarpoonSlowComponent, ComponentRemove>(OnSlowComponentRemove);
    }

    private void OnMeleeHit(Entity<STHarpoonComponent> weapon, ref MeleeHitEvent args)
    {
        if (!args.IsHit)
            return;

        if (args.HitEntities.Count == 0)
            return;

        foreach (var target in args.HitEntities)
        {
            ApplySlowOnHit(target);
        }
    }

    private void OnProjectileHit(Entity<STHarpoonComponent> weapon, ref ProjectileHitEvent args)
    {
        ApplySlowOnHit(args.Target);
    }

    private void ApplySlowOnHit(EntityUid target)
    {
        if (_timing.ApplyingState)
            return;

        var slow = EnsureComp<STHarpoonSlowComponent>(target);
        slow.ExpiresAt = _timing.CurTime + SlowDuration;
        Dirty(target, slow);

        _slow.TrySlowdown(target, SlowDuration);
    }

    private void OnSlowComponentShutdown(Entity<STHarpoonSlowComponent> ent, ref ComponentShutdown args)
    {
        if (_net.IsClient)
            return;

        RemCompDeferred<RMCSlowdownComponent>(ent.Owner);
    }

    private void OnSlowComponentRemove(Entity<STHarpoonSlowComponent> ent, ref ComponentRemove args)
    {
        if (!TerminatingOrDeleted(ent))
            _speed.RefreshMovementSpeedModifiers(ent);
    }
}
