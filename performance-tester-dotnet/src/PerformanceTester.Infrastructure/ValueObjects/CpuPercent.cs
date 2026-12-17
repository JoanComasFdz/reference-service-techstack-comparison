using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// Value object for CPU usage percentage (>= 0, can exceed 100% on multi-core systems).
/// Shared by the monitoring slices (ProcessMonitoring, DockerMonitoring).
/// </summary>
public sealed record CpuPercent : NonNegativeDouble
{
    private CpuPercent(double value) : base(value) { }

    /// <summary>Parses <paramref name="value"/>. Fails when it is negative.</summary>
    public static Result<CpuPercent, string> Parse(double value) => Parse(value, "CPU percent", v => new CpuPercent(v));

    /// <summary>Same as <see cref="Parse"/>. Kept for DockerMonitoring until step 7 of the plan.</summary>
    public static Result<CpuPercent, string> Create(double value) => Create(value, "CPU percent", v => new CpuPercent(v));

    /// <summary>Builds a value without checking it. Kept for DockerMonitoring until step 7; new code uses <see cref="Parse"/>.</summary>
    public static CpuPercent FromDouble(double value) => new(value);
}
