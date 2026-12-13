using System.Threading.Tasks;
using BenchmarkDotNet.Attributes;
using Content.IntegrationTests;
using Content.IntegrationTests.Pair;
using Robust.Shared.Analyzers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.Benchmarks
{
    [Virtual]
    public partial class EntityManagerGetAllComponents
    {
        private TestPair _pair = default!; // Stories-BenchmarksFix
        private IEntityManager _entityManager;

        [Params(5000)] public int N { get; set; }

        public static void TestRun()
        {
            var x = new EntityManagerGetAllComponents
            {
                N = 500
            };
            x.Setup();
            x.Run();
        }

        [GlobalSetup]
        public void Setup()
        {
            // Stories-BenchmarksFix-Start
            BenchmarkHelper.SetPathOffset("../../../../");
            PoolManager.Startup(typeof(EntityManagerGetAllComponents).Assembly);
            _pair = PoolManager.GetServerClient().GetAwaiter().GetResult();
            _entityManager = _pair.Server.EntMan;

            _pair.Server.WaitPost(() =>
            {
                for (var i = 0; i < N; i++)
                {
                    var entity = _entityManager.SpawnEntity(null, EntityCoordinates.Invalid);
                    _entityManager.AddComponent<DummyComponent>(entity);
                }
            }).GetAwaiter().GetResult();
            // Stories-BenchmarksFix-End
        }

        // Stories-BenchmarksFix-Start
        [GlobalCleanup]
        public async Task Cleanup()
        {
            await _pair.DisposeAsync();
            PoolManager.Shutdown();
        }
        // Stories-BenchmarksFix-End

        [Benchmark]
        public int Run()
        {
            var count = 0;

            foreach (var _ in _entityManager.EntityQuery<DummyComponent>(true))
            {
                count += 1;
            }

            return count;
        }

        [Benchmark]
        public int Noop()
        {
            var count = 0;

            _entityManager.TryGetComponent(default, out DummyComponent _);

            return count;
        }

        [RegisterComponent] // Stories-BenchmarksFix
        private sealed partial class DummyComponent : Component
        {
        }
    }
}

