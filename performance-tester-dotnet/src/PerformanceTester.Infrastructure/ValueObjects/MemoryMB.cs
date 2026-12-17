using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// Value object for memory usage in megabytes (>= 0).
/// Shared by the monitoring slices (ProcessMonitoring, DockerMonitoring).
/// </summary>
public sealed record MemoryMB : NonNegativeDouble
{
    private MemoryMB(double value) : base(value) { }

    /// <summary>Parses <paramref name="value"/>. Fails when it is negative.</summary>
    public static Result<MemoryMB, string> Parse(double value) => Parse(value, "Memory MB", v => new MemoryMB(v));

    /// <summary>Same as <see cref="Parse"/>. Kept for DockerMonitoring until step 7 of the plan.</summary>
    public static Result<MemoryMB, string> Create(double value) => Create(value, "Memory MB", v => new MemoryMB(v));

    /// <summary>Builds a value without checking it. Kept for DockerMonitoring until step 7; new code uses <see cref="Parse"/>.</summary>
    public static MemoryMB FromDouble(double value) => new(value);
}
