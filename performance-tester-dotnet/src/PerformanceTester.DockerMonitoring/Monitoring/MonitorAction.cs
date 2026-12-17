using Dunet;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;

namespace PerformanceTester.DockerMonitoring.Monitoring;

/// <summary>
/// An effect <see cref="ConnectionDecider"/> asks the shell to carry out. Describes the effect; does not perform it.
/// </summary>
[Union]
internal partial record MonitorAction
{
    /// <summary>Store <paramref name="Metrics"/> with the collected samples.</summary>
    partial record RecordSample(DockerMetrics Metrics);

    /// <summary>Send <paramref name="Progress"/> to the caller's progress callback.</summary>
    partial record Report(DockerMonitorProgress Progress);

    /// <summary>Release the caller waiting in <see cref="DockerMonitor.StartMonitoringAsync"/> for this container.</summary>
    partial record SignalFirstSample;

    /// <summary>Forget the cached container ID, so the next lookup asks Docker again.</summary>
    partial record InvalidateContainerId;

    /// <summary>Log that resolving the container failed.</summary>
    partial record LogResolveFailed(string Error);

    /// <summary>Log that the stream dropped and when the monitor retries.</summary>
    partial record LogDisconnected(Option<Exception> Error, AttemptCount Failures, TimeSpan RetryIn);

    /// <summary>Log that the container wasn't found when reconnecting; the last known ID is used.</summary>
    partial record LogContainerNotFoundOnReconnect;

    /// <summary>Log that the monitor gave up after <paramref name="Attempts"/> failed attempts.</summary>
    partial record LogGaveUp(AttemptCount Attempts);
}
