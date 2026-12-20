using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.DockerMonitoring;

/// <summary>
/// Resource usage of a Docker container at one point in time.
/// </summary>
/// <param name="Timestamp">When Docker read the metrics (UTC).</param>
/// <param name="ContainerId">Docker container ID.</param>
/// <param name="ContainerName">Container name.</param>
/// <param name="CpuPercent">CPU usage, 100 per fully used core, as <c>docker stats</c> reports it.</param>
/// <param name="MemoryMB">Memory usage.</param>
public sealed record DockerMetrics(
    DateTimeOffset Timestamp,
    ContainerId ContainerId,
    NonEmptyString ContainerName,
    CpuPercent CpuPercent,
    MemoryMB MemoryMB);
