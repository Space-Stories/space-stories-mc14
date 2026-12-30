using Content.Server.Storage.Components;
using Content.Shared._RMC14.Xenonids.Gorilla;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Storage;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;

namespace Content.Server._RMC14.Xenonids.Gorilla;

public sealed class XenoGorillaThrowServerSystem : EntitySystem
{
    [Dependency] private readonly DamageableSystem _damage = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly INetManager _net = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<XenoGorillaThrownComponent, XenoGorillaThrowImpactEvent>(OnThrowImpact);
    }

    private void OnThrowImpact(Entity<XenoGorillaThrownComponent> ent, ref XenoGorillaThrowImpactEvent args)
    {
        if (!_net.IsServer || TerminatingOrDeleted(args.Thrown) ||
            EntityManager.IsQueuedForDeletion(args.Thrown) ||
            !TryComp(args.Owner, out XenoGorillaComponent? gorilla))
            return;

        // Storage crates and lockers should survive being thrown into something.
        if (HasComp<StorageComponent>(args.Thrown) ||
            HasComp<EntityStorageComponent>(args.Thrown))
            return;

        var impactDamage = TryComp(args.Thrown, out XenoGorillaThrowableComponent? throwable) &&
                           throwable.ImpactSelfDamage.DamageDict.Count > 0
            ? throwable.ImpactSelfDamage
            : gorilla.DefaultThrowable.ImpactSelfDamage;

        if (impactDamage.DamageDict.Count > 0 && HasComp<DamageableComponent>(args.Thrown))
            _damage.TryChangeDamage(args.Thrown, impactDamage,
                ignoreResistances: true, origin: args.Owner, tool: args.Thrown);

        if (TerminatingOrDeleted(args.Thrown) || EntityManager.IsQueuedForDeletion(args.Thrown))
            return;

        if (gorilla.DefaultThrowable.DestroyOnHit)
        {
            _audio.PlayPvs(gorilla.ThrowDestroySound, args.Thrown);
            QueueDel(args.Thrown);
        }
    }
}
