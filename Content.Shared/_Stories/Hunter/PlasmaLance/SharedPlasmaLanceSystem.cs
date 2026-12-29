using Content.Shared._RMC14.Explosion;
using Content.Shared._RMC14.Xenonids;
using Content.Shared._Stories.Hunter.PlasmaLance;
using Content.Shared.Coordinates;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.FixedPoint;
using Content.Shared.Humanoid;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Projectiles;
using Content.Shared.Stunnable;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Shared._Stories.Hunter.PlasmaLance;

public abstract partial class SharedPlasmaLanceSystem : EntitySystem
{
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly SharedRMCExplosionSystem _rmcExplosion = default!;
    [Dependency] private readonly SharedStunSystem _stun = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly IPrototypeManager _prototype = default!;

    private const float AoERadius = 3f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PlasmaLanceProjectileComponent, ProjectileHitEvent>(OnProjectileHit);

        SubscribeLocalEvent<MobStateComponent, BeforeDamageChangedEvent>(OnHitscanHit);
    }

    private void OnProjectileHit(Entity<PlasmaLanceProjectileComponent> ent, ref ProjectileHitEvent args)
    {
        if (!TryComp<PlasmaLanceComponent>(ent.Owner, out var lance))
            return;

        var target = args.Target;
        var targetCoords = _transform.GetMapCoordinates(target);
        TriggerLanceImpact(lance, targetCoords, ent.Owner, target);
    }

    private void OnHitscanHit(Entity<MobStateComponent> uid, ref BeforeDamageChangedEvent args)
    {
        if (args.Origin is not { } gunUid || !TryComp<PlasmaLanceComponent>(gunUid, out var lance))
            return;

        var target = uid.Owner;
        var targetCoords = _transform.GetMapCoordinates(target);
        TriggerLanceImpact(lance, targetCoords, gunUid, target);
    }

    private void TriggerLanceImpact(PlasmaLanceComponent lance, MapCoordinates coords, EntityUid cause, EntityUid target)
    {
        if (HasComp<XenoComponent>(target))
        {
            return;
        }

        if (HasComp<HumanoidAppearanceComponent>(target))
        {
            var heatType = _prototype.Index<DamageTypePrototype>("Heat");
            var bonusDamage = new DamageSpecifier(heatType, FixedPoint2.New(lance.HumanoidBonusDamage));
            _rmcExplosion.DoDirectExplosionDamage(cause, target, cause, "RMC", bonusDamage);
        }

        _stun.TrySlowdown(target, lance.WeakenTime, false);
        _stun.TryParalyze(target, lance.ParalyzeTime, false);

        var nearby = _lookup.GetEntitiesInRange(coords, AoERadius);
        foreach (var nearbyEnt in nearby)
        {
            if (nearbyEnt == target)
                continue;

            if (!HasComp<MobStateComponent>(nearbyEnt))
                continue;

            if (_mobState.IsDead(nearbyEnt))
                continue;

            if (HasComp<XenoComponent>(nearbyEnt))
                continue;

            var aoeDamage = new DamageSpecifier(
                _prototype.Index<DamageTypePrototype>("Heat"),
                FixedPoint2.New(lance.BaseDamage * 0.75f)
            );
            _rmcExplosion.DoDirectExplosionDamage(cause, nearbyEnt, cause, "RMC", aoeDamage);
            _stun.TrySlowdown(nearbyEnt, lance.WeakenTime, false);
            _stun.TryParalyze(nearbyEnt, lance.ParalyzeTime, false);
        }
    }
}
