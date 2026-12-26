using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// Value object for memory usage in megabytes (>= 0).
/// Shared by the monitoring slices (ProcessMonitoring, DockerMonitoring, SystemMonitoring).
/// </summary>
public sealed record MemoryMB : NonNegative<double, MemoryMB>
{
    private MemoryMB(double value) : base(value) { }

    /// <summary>Parses <paramref name="value"/>. Fails when it is negative.</summary>
    public static Result<MemoryMB, string> Parse(double value) => Parse(value, "Memory MB", v => new MemoryMB(v));
}
