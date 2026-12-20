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
    /// nullable, so an incomplete push is skipped rather than measured. A push that does not say how many CPUs the
    /// container can use is skipped too: without that count the CPU share cannot be scaled, and reporting 0 % would
    /// let an unmeasured container win the CPU ranking. The sample is timestamped with <see cref="SampledAt"/>.
    /// </summary>
    public static Option<DockerMetrics> ToMetrics(
        ContainerStatsResponse stats,
        ContainerId containerId,
        NonEmptyString containerName,
        DateTime receivedAt)
    {
        if (stats.ID is null
            || stats.MemoryStats?.Usage is not { } memoryUsage
            || stats.PreCPUStats?.SystemUsage is not > 0
            || CountOnlineCpus(stats.CPUStats) == 0)
        {
            return new Option<DockerMetrics>.None();
        }

        var cpuPercent = CalculateCpuPercent(stats);
        var memoryBytes = CalculateMemoryBytes(memoryUsage, stats.MemoryStats.Stats);
        var memoryMegabytes = Math.Round(memoryBytes / BytesPerMegabyte, 2);
        // The CPU formula returns 0 unless both deltas are positive, and memory usage is unsigned:
        // neither can be negative.
        var cpu = CpuPercent.Parse(cpuPercent).OrThrow();
        var memory = MemoryMB.Parse(memoryMegabytes).OrThrow();
        var metrics = new DockerMetrics
        {
            Timestamp = SampledAt(stats, receivedAt),
            ContainerId = containerId,
            ContainerName = containerName,
            CpuPercent = cpu,
            MemoryMB = memory,
        };
        return new Option<DockerMetrics>.Some(metrics);
    }

    /// <summary>
    /// When Docker took the reading in <paramref name="stats"/>: its <c>read</c> field, in UTC. Falls back to
    /// <paramref name="receivedAt"/>, when the push reached the tester, if Docker left the field out.
    /// </summary>
    /// <remarks>
    /// Docker's own time is used because the time a push is received depends on when the tester gets to it,
    /// not when the container was measured. Docker sends the field in UTC; a value without a kind is taken as UTC.
    /// </remarks>
    public static DateTime SampledAt(ContainerStatsResponse stats, DateTime receivedAt) =>
        stats.Read.Kind switch
        {
            _ when stats.Read == default => receivedAt,
            DateTimeKind.Utc => stats.Read,
            DateTimeKind.Local => stats.Read.ToUniversalTime(),
            _ => DateTime.SpecifyKind(stats.Read, DateTimeKind.Utc),
        };

    /// <summary>
    /// Memory the container uses, in bytes: <paramref name="usage"/> minus the inactive page cache, the file pages the
    /// kernel can drop without the container noticing. That is <c>total_inactive_file</c> on cgroup v1 and
    /// <c>inactive_file</c> on cgroup v2. The usage as it is when neither is present or neither is below it.
    /// </summary>
    /// <remarks>
    /// Matches <c>docker stats</c>. Docker's raw usage counts the page cache, which grows with what a container reads
    /// and writes (PostgreSQL's data files, RabbitMQ's message store) rather than with what it holds in memory.
    /// </remarks>
    public static double CalculateMemoryBytes(ulong usage, IDictionary<string, ulong>? breakdown)
    {
        if (breakdown is null)
        {
            return usage;
        }

        if (breakdown.TryGetValue("total_inactive_file", out var cgroupV1Cache) && cgroupV1Cache < usage)
        {
            return usage - cgroupV1Cache;
        }

        if (breakdown.TryGetValue("inactive_file", out var cgroupV2Cache) && cgroupV2Cache < usage)
        {
            return usage - cgroupV2Cache;
        }

        return usage;
    }

    /// <summary>
    /// CPU percentage between the previous and the current reading in <paramref name="stats"/>:
    /// (CPU delta / system delta) × online CPUs × 100, rounded to two decimals. 0 unless both deltas are positive.
    /// Callers check <see cref="CountOnlineCpus"/> first: with no CPU count the result is 0, not a measurement.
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

        var onlineCpus = CountOnlineCpus(stats.CPUStats);
        var percent = cpuDelta / systemDelta * onlineCpus * 100.0;
        return Math.Round(percent, 2);
    }

    /// <summary>
    /// How many CPUs the container can use: <c>online_cpus</c>, or the length of <c>percpu_usage</c> when Docker
    /// leaves <c>online_cpus</c> out (older daemons on cgroup v1). 0 when Docker reports neither.
    /// </summary>
    /// <remarks>
    /// The same fallback as <c>docker stats</c>. The host's CPU count is not used: a container limited with
    /// <c>--cpuset-cpus</c> sees fewer CPUs, and scaling by the host count would overstate its usage.
    /// </remarks>
    public static uint CountOnlineCpus(CPUStats? cpuStats)
    {
        if (cpuStats?.OnlineCPUs is > 0 and var online)
        {
            return online;
        }

        return (uint)(cpuStats?.CPUUsage?.PercpuUsage?.Count ?? 0);
    }
}
