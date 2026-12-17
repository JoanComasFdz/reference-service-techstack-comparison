using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.DockerMonitoring;

/// <summary>
/// Resource usage of a Docker container at one point in time.
/// </summary>
public sealed record DockerMetrics
{
    /// <summary>When the metrics were read (UTC).</summary>
    public required DateTime Timestamp { get; init; }

    /// <summary>Docker container ID.</summary>
    public required ContainerId ContainerId { get; init; }

    /// <summary>Container name.</summary>
    public required NonEmptyString ContainerName { get; init; }

    /// <summary>CPU usage, 100 per fully used core, as <c>docker stats</c> reports it.</summary>
    public required CpuPercent CpuPercent { get; init; }

    /// <summary>Memory usage.</summary>
    public required MemoryMB MemoryMB { get; init; }
}
