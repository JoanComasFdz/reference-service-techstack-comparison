using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// Value object for CPU usage percentage (>= 0, can exceed 100% on multi-core systems).
/// Shared by the monitoring slices (ProcessMonitoring, DockerMonitoring).
/// </summary>
public sealed record CpuPercent : NonNegativeDouble
{
    private CpuPercent(double value) : base(value) { }

    /// <summary>Checks that <paramref name="value"/> is not negative.</summary>
    public static Result<CpuPercent, string> Create(double value) => Create(value, "CPU percent", v => new CpuPercent(v));

    /// <summary>Builds a value without checking it.</summary>
    public static CpuPercent FromDouble(double value) => new(value);
}
