using Dunet;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.DockerMonitoring.Monitoring;

/// <summary>
/// The states the monitoring loop acts on. Each state implies the effect the shell carries out next.
/// Stopping is not a state: <see cref="ConnectionDecider"/> returns <see cref="MonitorStep.StopMonitoring"/> instead.
/// </summary>
[Union]
internal partial record ConnectionState
{
    /// <summary>Effect: resolve the container name to an ID.</summary>
    partial record Starting;

    /// <summary>Effect: open the stats stream and read its first valid stats.</summary>
    /// <param name="ContainerId">The container to stream.</param>
    /// <param name="Failures">Failed attempts in a row so far.</param>
    /// <param name="Backoff">How long to wait before the next attempt if this one fails.</param>
    /// <param name="Samples">Samples collected so far, over all connections.</param>
    partial record Connecting(ContainerId ContainerId, AttemptCount Failures, TimeSpan Backoff, SampleCount Samples);

    /// <summary>Effect: read the next stats from the open stream.</summary>
    /// <param name="ContainerId">The container being streamed.</param>
    /// <param name="Stream">The open stream.</param>
    /// <param name="Samples">Samples collected so far, over all connections.</param>
    partial record Streaming(ContainerId ContainerId, IAsyncEnumerator<DockerMetrics> Stream, SampleCount Samples);

    /// <summary>Effect: wait <paramref name="Backoff"/>, then resolve the container again (it may have restarted).</summary>
    /// <param name="ContainerId">The last known container ID.</param>
    /// <param name="Failures">Failed attempts in a row so far.</param>
    /// <param name="Backoff">How long to wait before reconnecting.</param>
    /// <param name="Samples">Samples collected so far, over all connections.</param>
    partial record Reconnecting(ContainerId ContainerId, AttemptCount Failures, TimeSpan Backoff, SampleCount Samples);
}
