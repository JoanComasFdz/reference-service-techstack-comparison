using Docker.DotNet.Models;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.DockerMonitoring.Stats;

/// <summary>
/// Turns the stats Docker pushes into <see cref="DockerMetrics"/>.
/// </summary>
internal static class DockerStats
{
    private const double BytesPerMegabyte = 1024.0 * 1024.0;

    /// <summary>
    /// Builds the metrics for <paramref name="stats"/>, or returns <c>None</c> when the push is incomplete. Docker's
    /// first push has no previous CPU reading (<c>PreCPUStats</c> is zeroed), and Docker.DotNet models every field as
    /// nullable, so an incomplete push is skipped rather than measured.
    /// </summary>
    public static Option<DockerMetrics> ToMetrics(
        ContainerStatsResponse stats,
        ContainerId containerId,
        NonEmptyString containerName,
        DateTime readAt)
    {
        if (stats.ID is null
            || stats.MemoryStats?.Usage is not { } memoryUsage
            || stats.PreCPUStats?.SystemUsage is not > 0)
        {
            return new Option<DockerMetrics>.None();
        }

        var cpuPercent = CalculateCpuPercent(stats);
        var memoryMegabytes = Math.Round(memoryUsage / BytesPerMegabyte, 2);
        // The CPU formula returns 0 unless both deltas are positive, and memory usage is unsigned:
        // neither can be negative.
        var cpu = CpuPercent.Parse(cpuPercent).OrThrow();
        var memory = MemoryMB.Parse(memoryMegabytes).OrThrow();
        var metrics = new DockerMetrics
        {
            Timestamp = readAt,
            ContainerId = containerId,
            ContainerName = containerName,
            CpuPercent = cpu,
            MemoryMB = memory,
        };
        return new Option<DockerMetrics>.Some(metrics);
    }

    /// <summary>
    /// CPU percentage between the previous and the current reading in <paramref name="stats"/>:
    /// (CPU delta / system delta) × online CPUs × 100, rounded to two decimals. 0 unless both deltas are positive.
    /// </summary>
    /// <remarks>
    /// Matches <c>docker stats</c>. Docker sends the previous reading with each push, so no state is needed.
    /// Process CPU is calculated differently, against wall-clock time; see the ProcessMonitoring slice.
    /// </remarks>
    public static double CalculateCpuPercent(ContainerStatsResponse stats)
    {
        var cpuDelta = (double)(stats.CPUStats?.CPUUsage?.TotalUsage ?? 0) - (stats.PreCPUStats?.CPUUsage?.TotalUsage ?? 0);
        var systemDelta = (double)(stats.CPUStats?.SystemUsage ?? 0) - (stats.PreCPUStats?.SystemUsage ?? 0);
        if (systemDelta <= 0 || cpuDelta <= 0)
        {
            return 0.0;
        }

        var onlineCpus = stats.CPUStats?.OnlineCPUs ?? 0;
        var percent = cpuDelta / systemDelta * onlineCpus * 100.0;
        return Math.Round(percent, 2);
    }
}
