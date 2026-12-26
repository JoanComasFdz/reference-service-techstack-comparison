using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// Value object for CPU usage percentage (>= 0, can exceed 100% on multi-core systems).
/// Shared by the monitoring slices (ProcessMonitoring, DockerMonitoring, SystemMonitoring).
/// </summary>
public sealed record CpuPercent : NonNegative<double, CpuPercent>
{
    private CpuPercent(double value) : base(value) { }

    /// <summary>Parses <paramref name="value"/>. Fails when it is negative.</summary>
    public static Result<CpuPercent, string> Parse(double value) => Parse(value, "CPU percent", v => new CpuPercent(v));
}
