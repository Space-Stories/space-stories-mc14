using Content.Shared._RMC14.Emplacements;
using Content.Shared._RMC14.Tether;
using Content.Shared._Stories.ZLevels.Core.EntitySystems;
using Content.Shared.Throwing;
using Robust.Shared.Physics.Events;
using Robust.Shared.Timing;

namespace Content.Shared._RMC14.Xenonids.Hook;

public sealed partial class XenoHookSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!; // Stories-HookZLevelFix

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<XenoHookComponent, MoveEvent>(OnHookSourceMove);
        SubscribeLocalEvent<XenoHookComponent, EntityTerminatingEvent>(OnHookDelete);
        SubscribeLocalEvent<XenoHookedComponent, StopThrowEvent>(OnHookedStop);
        SubscribeLocalEvent<XenoHookedComponent, ComponentShutdown>(OnHookedRemoved);
        SubscribeLocalEvent<XenoHookedComponent, PreventCollideEvent>(OnHookedPreventCollide);
        SubscribeLocalEvent<XenoHookedComponent, ZLevelMapMoveEvent>(OnHookedZLevelMove); // Stories-HookZLevelFix
    }

    // Stories-HookZLevelFix-Start
    private void OnHookedZLevelMove(Entity<XenoHookedComponent> ent, ref ZLevelMapMoveEvent args)
    {
        RemCompDeferred<XenoHookedComponent>(ent);
    }
    // Stories-HookZLevelFix-End

    private void OnHookSourceMove(Entity<XenoHookComponent> xeno, ref MoveEvent args)
    {
        if (xeno.Comp.Hooked.Count == 0)
            return;

        List<EntityUid> toRemove = new();

        foreach (var hooked in xeno.Comp.Hooked)
        {
            if (!TryComp<XenoHookedComponent>(hooked, out var hookComp))
            {
                toRemove.Add(hooked);
            }
        }

        foreach (var ent in toRemove)
        {
            xeno.Comp.Hooked.Remove(ent);
        }
    }

    private void OnHookDelete(Entity<XenoHookComponent> xeno, ref EntityTerminatingEvent args)
    {
        if (xeno.Comp.Hooked.Count == 0)
            return;

        foreach (var hooked in xeno.Comp.Hooked)
        {
            RemCompDeferred<XenoHookedComponent>(hooked);
        }

        xeno.Comp.Hooked.Clear();
    }

    private void OnHookedStop(Entity<XenoHookedComponent> ent, ref StopThrowEvent args)
    {
        RemCompDeferred<XenoHookedComponent>(ent);
    }

    private void OnHookedRemoved(Entity<XenoHookedComponent> ent, ref ComponentShutdown args)
    {
        RemCompDeferred<RMCTetherComponent>(ent);
    }

    private void OnHookedPreventCollide(Entity<XenoHookedComponent> ent, ref PreventCollideEvent args)
    {
        if (HasComp<WeaponMountComponent>(args.OtherEntity))
            args.Cancelled = true;
    }

    public bool TryHookTarget(Entity<XenoHookComponent> xeno, EntityUid target)
    {
        //No double hooks
        if (HasComp<XenoHookedComponent>(target))
            return false;

        EnsureComp<XenoHookedComponent>(target);
        xeno.Comp.Hooked.Add(target);
        Dirty(xeno);

        var tether = EnsureComp<RMCTetherComponent>(target);
        tether.TetherOrigin = xeno;
        tether.RemoveAt = _timing.CurTime + TimeSpan.FromSeconds(5); // Stories-HookZLevelFix
        Dirty(target, tether);

        return true;
    }
}
