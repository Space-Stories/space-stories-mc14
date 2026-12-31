using Content.Server._RMC14.NPC.HTN;
using Content.Server.NPC.HTN;
using Content.Server.NPC.Systems;
using Content.Shared._RMC14.Dropship;
using Content.Shared._RMC14.NPC;
using Content.Shared._Stories.ZLevels.Core.EntitySystems;

namespace Content.Server._RMC14.NPC;

public sealed partial class RMCNPCSystem : SharedRMCNPCSystem
{
    [Dependency] private NPCSystem _npc = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedZLevelsSystem _zLevels = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DropshipLandedOnPlanetEvent>(OnDropshipLandedOnPlanet);

        SubscribeLocalEvent<SleepNPCComponent, MapInitEvent>(OnSleepNPCMapInit, after: [typeof(HTNSystem)]);
    }

    private void OnDropshipLandedOnPlanet(ref DropshipLandedOnPlanetEvent ev)
    {
        if (!TryComp(ev.Dropship, out TransformComponent? dropshipTransform))
            return;

        var wake = EntityQueryEnumerator<WakeNPCOnDropshipLandingComponent, TransformComponent>();
        while (wake.MoveNext(out var uid, out var npc, out var npcTransform))
        {
            if (npc.FirstOnly && npc.Attempted)
                continue;

            // Stories-ZLevels-Start
            var sameMap = dropshipTransform.MapUid == npcTransform.MapUid;
            if (sameMap)
            {
                npc.Attempted = true;
                if (!_transform.InRange(dropshipTransform.Coordinates, npcTransform.Coordinates, npc.Range))
                    continue;
            }
            else if (dropshipTransform.MapUid is { } dMap &&
                     npcTransform.MapUid is { } nMap &&
                     _zLevels.TryGetMapNetwork(dMap, out var dNet) &&
                     _zLevels.TryGetMapNetwork(nMap, out var nNet) &&
                     dNet.Owner == nNet.Owner)
            {
                npc.Attempted = true;
                var delta = _transform.GetWorldPosition(dropshipTransform) - _transform.GetWorldPosition(npcTransform);
                if (delta.LengthSquared() > npc.Range * npc.Range)
                    continue;
            }
            else
            {
                continue;
            }
            // Stories-ZLevels-End

            WakeNPC(uid);
        }
    }

    private void OnSleepNPCMapInit(Entity<SleepNPCComponent> ent, ref MapInitEvent args)
    {
        SleepNPC(ent);
    }

    public override void SleepNPC(EntityUid id)
    {
        base.SleepNPC(id);
        _npc.SleepNPC(id);
    }

    public override void WakeNPC(EntityUid id)
    {
        base.WakeNPC(id);
        _npc.WakeNPC(id);
    }
}
