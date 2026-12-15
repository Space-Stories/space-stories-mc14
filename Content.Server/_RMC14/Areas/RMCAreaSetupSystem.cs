using Content.Server.GameTicking;
using Content.Server.GameTicking.Events;
using Content.Shared._RMC14.Areas;
using Content.Shared._RMC14.Spawners;

namespace Content.Server._RMC14.Areas;

public sealed class RMCAreaSetupSystem : EntitySystem
{
    [Dependency] private readonly AreaSystem _area = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<RoundStartingEvent>(OnRoundStarting);
        // Stories-HiveSetupZLevels-Start
        SubscribeLocalEvent<GameRunLevelChangedEvent>(OnGameRunLevelChanged);
        // Stories-HiveSetupZLevels-End
    }

    private void OnRoundStarting(RoundStartingEvent ev)
    {
        // Stories-HiveSetupZLevels-Start
        UnlockXenoLeaderSpawnAreas();
    }

    private void OnGameRunLevelChanged(GameRunLevelChangedEvent ev)
    {
        if (ev.New != GameRunLevel.InRound)
            return;

        UnlockXenoLeaderSpawnAreas();
    }

    private void UnlockXenoLeaderSpawnAreas()
    {
        // Stories-HiveSetupZLevels-End
        var spawns = EntityQueryEnumerator<XenoLeaderSpawnPointComponent>();
        while (spawns.MoveNext(out var uid, out _))
        {
            if (!_area.TryGetArea(uid, out var area, out _))
                continue;

            // Stories-HiveSetupZLevels-Start
            if (area.Value.Comp.Unweedable || !area.Value.Comp.ResinAllowed)
                continue;
            // Stories-HiveSetupZLevels-End

            _area.SetXenoHiveSetupRestriction(area.Value, null);
        }
    }
}
