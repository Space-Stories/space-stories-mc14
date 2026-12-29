using System.Reflection;
using Robust.Shared.IoC;

namespace Content.Benchmarks;

internal static class BenchmarkHelper
{
    public static void SetPathOffset(string offset)
    {
        typeof(IoCManager).Assembly
            .GetType("Robust.Shared.ProgramShared")?
            .GetField("PathOffset", BindingFlags.Public | BindingFlags.Static)?
            .SetValue(null, offset);
    }
}
