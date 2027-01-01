using Prometheus;
using Robust.Shared.Timing;

namespace Content.Server._Stories.Diagnostics;

public sealed class STMemoryMetricsSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(10);

    private static readonly string[] GenerationLabels = ["gen0", "gen1", "gen2", "loh", "poh"];

    private static readonly Gauge GcGenerationBytes = Metrics.CreateGauge(
        "st_memory_gc_generation_bytes",
        "GC generation size after the last collection in bytes.",
        new GaugeConfiguration
        {
            LabelNames = ["generation"],
        });

    private static readonly Gauge GcFragmentedBytes = Metrics.CreateGauge(
        "st_memory_gc_fragmented_bytes",
        "GC heap fragmentation in bytes.");

    private static readonly Gauge GcCommittedBytes = Metrics.CreateGauge(
        "st_memory_gc_committed_bytes",
        "Total GC committed memory in bytes.");

    private static readonly Gauge GcHeapLimitBytes = Metrics.CreateGauge(
        "st_memory_gc_heap_limit_bytes",
        "Total available memory for GC in bytes.");

    private static readonly Gauge GcPinnedObjects = Metrics.CreateGauge(
        "st_memory_gc_pinned_objects",
        "Number of pinned objects in the GC heap.");

    private static readonly Gauge ProcessWorkingSetBytes = Metrics.CreateGauge(
        "st_memory_process_working_set_bytes",
        "Current process working set in bytes.");

    private static readonly Gauge EntityCount = Metrics.CreateGauge(
        "st_memory_entity_count",
        "Current number of entities.");

    private TimeSpan _nextUpdate;

    public override void Update(float frameTime)
    {
        var now = _timing.RealTime;
        if (now < _nextUpdate)
            return;

        _nextUpdate = now + UpdateInterval;

        var info = GC.GetGCMemoryInfo();
        var gens = info.GenerationInfo;
        var count = Math.Min(gens.Length, GenerationLabels.Length);
        for (var i = 0; i < count; i++)
        {
            GcGenerationBytes.WithLabels(GenerationLabels[i]).Set(gens[i].SizeAfterBytes);
        }

        GcFragmentedBytes.Set(info.FragmentedBytes);
        GcCommittedBytes.Set(info.TotalCommittedBytes);
        GcHeapLimitBytes.Set(info.TotalAvailableMemoryBytes);
        GcPinnedObjects.Set(info.PinnedObjectsCount);
        ProcessWorkingSetBytes.Set(Environment.WorkingSet);
        EntityCount.Set(EntityManager.EntityCount);
    }
}
