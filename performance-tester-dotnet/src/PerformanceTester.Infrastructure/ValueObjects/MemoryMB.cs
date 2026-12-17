using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// Value object for memory usage in megabytes (>= 0).
/// Shared by the monitoring slices (ProcessMonitoring, DockerMonitoring).
/// </summary>
public sealed record MemoryMB : NonNegativeDouble
{
    private MemoryMB(double value) : base(value) { }

    /// <summary>Checks that <paramref name="value"/> is not negative.</summary>
    public static Result<MemoryMB, string> Create(double value) => Create(value, "Memory MB", v => new MemoryMB(v));

    /// <summary>Builds a value without checking it.</summary>
    public static MemoryMB FromDouble(double value) => new(value);
}
