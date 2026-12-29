using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.Damage;

namespace Content.Shared._Stories.Medical.BodyZones;

public sealed partial class LocalizedBodySystem : EntitySystem
{
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedBodySystem _body = default!;

    private EntityQuery<LimbDamageComponent> _limbQuery;

    public override void Initialize()
    {
        base.Initialize();

        _limbQuery = GetEntityQuery<LimbDamageComponent>();

        SubscribeLocalEvent<LocalizedBodyComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<LocalizedBodyComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<LocalizedBodyComponent, BodyPartAddedEvent>(OnBodyPartAdded);
        SubscribeLocalEvent<LocalizedBodyComponent, BodyPartRemovedEvent>(OnBodyPartRemoved);
    }

    private void OnMapInit(Entity<LocalizedBodyComponent> ent, ref MapInitEvent args)
    {
        RefreshLimbs(ent);
    }

    private void OnStartup(Entity<LocalizedBodyComponent> ent, ref ComponentStartup args)
    {
        RefreshLimbs(ent);
        _appearance.SetData(ent, DamageVisualizerKeys.Disabled, true);
    }

    private void OnBodyPartAdded(Entity<LocalizedBodyComponent> ent, ref BodyPartAddedEvent args)
    {
        if (TerminatingOrDeleted(ent.Owner))
            return;

        RefreshLimbs(ent);
    }

    private void OnBodyPartRemoved(Entity<LocalizedBodyComponent> ent, ref BodyPartRemovedEvent args)
    {
        if (TerminatingOrDeleted(ent.Owner))
            return;

        RefreshLimbs(ent);
    }

    public bool TryGetLimb(Entity<LocalizedBodyComponent?> body, BodyZone zone, out Entity<LimbDamageComponent> limb)
    {
        limb = default;
        if (!Resolve(body, ref body.Comp, false))
            return false;

        var physicalZone = BodyZoneHelper.ToPhysicalZone(zone);
        if (!body.Comp.Limbs.TryGetValue(physicalZone, out var limbUid) || !_limbQuery.TryComp(limbUid, out var limbComp))
        {
            RefreshLimbs((body.Owner, body.Comp));
            if (!body.Comp.Limbs.TryGetValue(physicalZone, out limbUid) || !_limbQuery.TryComp(limbUid, out limbComp))
                return false;
        }

        limb = (limbUid, limbComp);
        return true;
    }

    public void GetLimbs(Entity<LocalizedBodyComponent?> body, List<Entity<LimbDamageComponent>> output)
    {
        output.Clear();
        if (!Resolve(body, ref body.Comp, false))
            return;

        if (body.Comp.Limbs.Count == 0)
            RefreshLimbs((body.Owner, body.Comp));

        foreach (var (_, limbUid) in body.Comp.Limbs)
        {
            if (_limbQuery.TryComp(limbUid, out var limbComp))
                output.Add((limbUid, limbComp));
        }
    }

    public void RefreshLimbs(Entity<LocalizedBodyComponent> body)
    {
        body.Comp.Limbs.Clear();

        if (TerminatingOrDeleted(body.Owner))
            return;

        if (!TryComp<BodyComponent>(body.Owner, out var bodyComp) || bodyComp.RootContainer?.ContainedEntity is null)
            return;

        foreach (var (partUid, _) in _body.GetBodyChildren(body.Owner, bodyComp))
        {
            if (!_limbQuery.TryComp(partUid, out var limbComp))
                continue;

            body.Comp.Limbs[limbComp.Zone] = partUid;
        }
    }
}
