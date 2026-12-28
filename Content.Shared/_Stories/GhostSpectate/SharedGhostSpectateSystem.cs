using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Content.Shared.Camera;
using Content.Shared.Ghost;
using Content.Shared.Mobs.Components;
using Content.Shared.Verbs;

namespace Content.Shared._Stories.GhostSpectate;

public abstract class SharedGhostSpectateSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MobStateComponent, GetVerbsEvent<AlternativeVerb>>(OnGetAlternativeVerbs);
        SubscribeLocalEvent<GhostSpectateComponent, GetEyeOffsetEvent>(OnGetEyeOffset);
    }

    private void OnGetEyeOffset(Entity<GhostSpectateComponent> ent, ref GetEyeOffsetEvent args)
    {
        if (ent.Comp.Target is not { } target || !Exists(target) || TerminatingOrDeleted(target))
            return;

        var ev = new GetEyeOffsetEvent();
        RaiseLocalEvent(target, ref ev);
        args.Offset += ev.Offset;
    }

    private void OnGetAlternativeVerbs(Entity<MobStateComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!HasComp<GhostComponent>(args.User) ||
            HasComp<GhostComponent>(args.Target) ||
            args.User == args.Target)
        {
            return;
        }

        var user = args.User;
        var target = args.Target;
        var isSpectatingTarget = TryComp<GhostSpectateComponent>(user, out var spectate) && spectate.Target == target;

        args.Verbs.Add(new AlternativeVerb
        {
            Priority = 9,
            Text = Loc.GetString(isSpectatingTarget ? "st-verb-ghost-spectate-stop" : "st-verb-ghost-spectate"),
            Act = () =>
            {
                if (isSpectatingTarget)
                    StopSpectating(user);
                else
                    StartSpectating(user, target);
            },
        });
    }

    public EntityUid? GetViewedEntity(EntityUid? viewer)
    {
        if (TryGetSpectatedTarget(viewer, out var target))
            return target;

        return viewer;
    }

    public bool IsSpectating(EntityUid? viewer)
    {
        return TryGetSpectatedTarget(viewer, out _);
    }

    public bool TryGetSpectatedTarget(EntityUid? viewer, [NotNullWhen(true)] out EntityUid target)
    {
        target = default;
        if (viewer == null ||
            !TryComp<GhostSpectateComponent>(viewer.Value, out var comp) ||
            comp.LifeStage > ComponentLifeStage.Running ||
            comp.Target is not { } spectated ||
            !Exists(spectated) ||
            TerminatingOrDeleted(spectated))
        {
            return false;
        }

        target = spectated;
        return true;
    }

    public virtual void StartSpectating(EntityUid ghost, EntityUid target) { }

    public virtual void StopSpectating(EntityUid ghost) { }

    protected void SetSpectateTarget(EntityUid ghost, GhostSpectateComponent comp, EntityUid? target)
    {
        comp.Target = target;
        Dirty(ghost, comp);
    }

    protected void SetPreviousEyeState(GhostSpectateComponent comp, bool drawFov, bool drawLight)
    {
        comp.PreviousDrawFov = drawFov;
        comp.PreviousDrawLight = drawLight;
    }

    protected void SetPreviousTargetZoom(GhostSpectateComponent comp, Vector2 zoom)
    {
        comp.PreviousTargetZoom = zoom;
    }

    protected void SetSubscribedRelay(GhostSpectateComponent comp, EntityUid? relay)
    {
        comp.SubscribedRelay = relay;
    }
}
