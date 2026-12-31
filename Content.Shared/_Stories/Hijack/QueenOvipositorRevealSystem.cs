using Content.Shared._RMC14.Dropship;
using Content.Shared._RMC14.Rules;
using Content.Shared._RMC14.TacticalMap;
using Content.Shared._RMC14.Xenonids.Egg;
using Content.Shared.NPC.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared._Stories.Hijack;

public sealed class QueenOvipositorRevealSystem : EntitySystem
{
    [Dependency] private readonly RMCPlanetSystem _planet = default!;

    private static readonly ProtoId<NpcFactionPrototype> MarineFaction = "UNMC";
    private static readonly ProtoId<NpcFactionPrototype> XenoFaction = "RMCXeno";

    public override void Initialize()
    {
        SubscribeLocalEvent<TacticalMapCollectRevealsEvent>(OnCollectReveals);
    }

    private void OnCollectReveals(ref TacticalMapCollectRevealsEvent args)
    {
        var query = EntityQueryEnumerator<XenoAttachedOvipositorComponent, TransformComponent>();
        while (query.MoveNext(out _, out _, out var xform))
        {
            var onDropship = xform.GridUid is { } grid && HasComp<DropshipComponent>(grid);
            var offPlanet = !_planet.IsOnPlanet(xform);
            if (!onDropship && !offPlanet)
                continue;

            args.Reveals.Add(new TacticalMapReveal(MarineFaction, XenoFaction, null, 0));
            return;
        }
    }
}
