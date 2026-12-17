using Dunet;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.DockerMonitoring;

/// <summary>
/// What happened while monitoring a container. Reported to the callback given to
/// <see cref="DockerMonitor.StartMonitoringAsync"/>.
/// </summary>
[Union]
public partial record DockerMonitorProgress
{
    /// <summary>Monitoring was requested.</summary>
    partial record MonitoringRequested(NonEmptyString ContainerName);

    /// <summary>Connecting to the container's stats stream; <paramref name="Attempt"/> is 0 the first time.</summary>
    partial record Connecting(NonEmptyString ContainerName, AttemptCount Attempt);

    /// <summary>The stream delivered its first valid stats.</summary>
    partial record Connected(NonEmptyString ContainerName);

    /// <summary>A sample was collected.</summary>
    partial record SampleCollected(NonEmptyString ContainerName, SampleCount SampleCount);

    /// <summary>The stream dropped; the monitor retries after <paramref name="RetryIn"/>.</summary>
    partial record Disconnected(NonEmptyString ContainerName, AttemptCount Failures, TimeSpan RetryIn);

    /// <summary>Monitoring gave up: the container doesn't exist, or too many attempts failed.</summary>
    partial record Failed(NonEmptyString ContainerName, string Reason);

    /// <summary>Monitoring stopped normally (the host stopped).</summary>
    partial record MonitoringCompleted(NonEmptyString ContainerName, SampleCount SampleCount);
}
