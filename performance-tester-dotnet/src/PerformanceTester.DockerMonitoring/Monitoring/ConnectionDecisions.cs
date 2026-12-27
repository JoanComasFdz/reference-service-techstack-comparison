using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.DockerMonitoring.Monitoring;

/// <summary>
/// The decisions of the monitoring loop: given the current state and what its effect observed, what happens next
/// and which effects to carry out.
/// </summary>
/// <remarks>
/// <list type="table">
/// <listheader><term>State + observation</term><description>Step</description></listheader>
/// <item><term>Starting + Resolved</term><description>Connect (attempt 0).</description></item>
/// <item><term>Starting + NotFound</term><description>Stop; report Failed.</description></item>
/// <item><term>Connecting + Connected</term><description>Stream; report Connected, record the first sample (releasing the caller if it is the first of the session).</description></item>
/// <item><term>Connecting + Dropped</term><description>One more failure: reconnect after the current backoff, or give up past the limit.</description></item>
/// <item><term>Streaming + Received</term><description>Keep streaming; record the sample.</description></item>
/// <item><term>Streaming + Dropped</term><description>The stream was working: reconnect after the initial backoff, counting one failure.</description></item>
/// <item><term>Reconnecting + Resolved</term><description>Connect again, to the container found again, with a longer backoff.</description></item>
/// <item><term>Reconnecting + NotFound</term><description>One more failure: wait a longer backoff, or give up past the limit.</description></item>
/// <item><term>any + Cancelled</term><description>Stop; report MonitoringCompleted.</description></item>
/// </list>
/// </remarks>
internal static class ConnectionDecisions
{
    /// <summary>Decides what follows resolving the container.</summary>
    public static MonitorStep Decide(ConnectionState.Starting state, Resolution resolution, ContainerName containerName) =>
        resolution.Match(
            resolved => ConnectFirstTime(resolved.ContainerId, containerName),
            notFound => StopBecauseNotFound(notFound.Error, containerName),
            cancelled => Complete(SampleCount.Zero, containerName));

    /// <summary>Decides what follows opening <paramref name="stream"/> and reading its first stats.</summary>
    public static MonitorStep Decide(
        ConnectionState.Connecting state,
        IAsyncEnumerator<DockerMetrics> stream,
        StreamRead first,
        ContainerName containerName) =>
        first.Match(
            received => StartStreaming(state, stream, received.Metrics, containerName),
            dropped => DisconnectWhileConnecting(state, dropped.Error, containerName),
            cancelled => Complete(state.Samples, containerName));

    /// <summary>Decides what follows reading the open stream.</summary>
    public static MonitorStep Decide(ConnectionState.Streaming state, StreamRead read, ContainerName containerName) =>
        read.Match(
            received => KeepStreaming(state, received.Metrics, containerName),
            dropped => DisconnectAfterStreaming(state, dropped.Error, containerName),
            cancelled => Complete(state.Samples, containerName));

    /// <summary>Decides what follows waiting the backoff and resolving the container again.</summary>
    public static MonitorStep Decide(ConnectionState.Reconnecting state, Resolution resolution, ContainerName containerName) =>
        resolution.Match(
            resolved => Reconnect(state, resolved.ContainerId, containerName),
            notFound => DecideNotFoundOnReconnect(state, notFound.Error, containerName),
            cancelled => Complete(state.Samples, containerName));

    private static MonitorStep ConnectFirstTime(ContainerId containerId, ContainerName containerName)
    {
        var connecting = new ConnectionState.Connecting(
            containerId,
            AttemptCount.Zero,
            ReconnectPolicy.InitialBackoff,
            SampleCount.Zero);
        var progress = new DockerMonitorProgress.Connecting(containerName, AttemptCount.Zero);
        IReadOnlyList<MonitorAction> actions = [new MonitorAction.Report(progress)];
        return new MonitorStep.KeepMonitoring(connecting, actions);
    }

    private static MonitorStep StopBecauseNotFound(string error, ContainerName containerName)
    {
        var failed = new DockerMonitorProgress.Failed(containerName, $"Failed to resolve container: {error}");
        IReadOnlyList<MonitorAction> actions =
        [
            new MonitorAction.LogResolveFailed(error),
            new MonitorAction.Report(failed),
        ];
        return new MonitorStep.StopMonitoring(actions);
    }

    private static MonitorStep StartStreaming(
        ConnectionState.Connecting state,
        IAsyncEnumerator<DockerMetrics> stream,
        DockerMetrics first,
        ContainerName containerName)
    {
        var count = state.Samples.Next();
        var isFirstSample = state.Samples.Value == 0;
        var connectedProgress = new DockerMonitorProgress.Connected(containerName);
        var sampleProgress = new DockerMonitorProgress.SampleCollected(containerName, count);
        var reportConnected = new MonitorAction.Report(connectedProgress);
        var record = new MonitorAction.RecordSample(first);
        var reportSample = new MonitorAction.Report(sampleProgress);
        IReadOnlyList<MonitorAction> actions = isFirstSample
            ? [reportConnected, record, reportSample, new MonitorAction.SignalFirstSample()]
            : [reportConnected, record, reportSample];
        var streaming = new ConnectionState.Streaming(stream, count);
        return new MonitorStep.KeepMonitoring(streaming, actions);
    }

    private static MonitorStep KeepStreaming(
        ConnectionState.Streaming state,
        DockerMetrics metrics,
        ContainerName containerName)
    {
        var count = state.Samples.Next();
        var sampleProgress = new DockerMonitorProgress.SampleCollected(containerName, count);
        IReadOnlyList<MonitorAction> actions =
        [
            new MonitorAction.RecordSample(metrics),
            new MonitorAction.Report(sampleProgress),
        ];
        var streaming = state with { Samples = count };
        return new MonitorStep.KeepMonitoring(streaming, actions);
    }

    private static MonitorStep DisconnectWhileConnecting(
        ConnectionState.Connecting state,
        Option<Exception> error,
        ContainerName containerName)
    {
        var failures = state.Failures.Next();
        var log = new MonitorAction.LogDisconnected(error, failures, state.Backoff);
        return Disconnect(failures, state.Backoff, state.Samples, log, containerName);
    }

    private static MonitorStep DisconnectAfterStreaming(
        ConnectionState.Streaming state,
        Option<Exception> error,
        ContainerName containerName)
    {
        var firstFailure = AttemptCount.Zero.Next();
        var backoff = ReconnectPolicy.InitialBackoff;
        var log = new MonitorAction.LogDisconnected(error, firstFailure, backoff);
        return Disconnect(firstFailure, backoff, state.Samples, log, containerName);
    }

    private static MonitorStep DecideNotFoundOnReconnect(
        ConnectionState.Reconnecting state,
        string error,
        ContainerName containerName)
    {
        var failures = state.Failures.Next();
        var backoff = ReconnectPolicy.CalculateNextBackoff(state.Backoff);
        var log = new MonitorAction.LogNotFoundOnReconnect(error, failures, backoff);
        return Disconnect(failures, backoff, state.Samples, log, containerName);
    }

    /// <summary>
    /// Waits <paramref name="backoff"/> before the next attempt, logging with <paramref name="log"/>; or gives up past
    /// the limit.
    /// </summary>
    private static MonitorStep Disconnect(
        AttemptCount failures,
        TimeSpan backoff,
        SampleCount samples,
        MonitorAction log,
        ContainerName containerName)
    {
        if (!ReconnectPolicy.CanRetry(failures))
        {
            return GiveUp(failures, samples, containerName);
        }

        var reconnecting = new ConnectionState.Reconnecting(failures, backoff, samples);
        var disconnected = new DockerMonitorProgress.Disconnected(containerName, failures, backoff);
        IReadOnlyList<MonitorAction> actions =
        [
            log,
            new MonitorAction.Report(disconnected),
        ];
        return new MonitorStep.KeepMonitoring(reconnecting, actions);
    }

    /// <summary>
    /// Stops for good. Before the first sample the caller still waits, so the start fails with the reason and the
    /// caller reports it; after it, the run goes on without this container, so the monitor logs that it gave up.
    /// </summary>
    private static MonitorStep GiveUp(AttemptCount attempts, SampleCount samples, ContainerName containerName)
    {
        var reason = $"Connection failed permanently after {attempts} attempts";
        var failed = new DockerMonitorProgress.Failed(containerName, reason);
        var report = new MonitorAction.Report(failed);
        if (samples.Value == 0)
        {
            var failStart = new MonitorAction.FailFirstSample($"Docker monitoring of container {containerName.Value} gave up: {reason}");
            IReadOnlyList<MonitorAction> failing = [report, failStart];
            return new MonitorStep.StopMonitoring(failing);
        }

        var log = new MonitorAction.LogGaveUp(attempts);
        IReadOnlyList<MonitorAction> giving = [log, report];
        return new MonitorStep.StopMonitoring(giving);
    }

    private static MonitorStep Reconnect(
        ConnectionState.Reconnecting state,
        ContainerId containerId,
        ContainerName containerName)
    {
        var backoff = ReconnectPolicy.CalculateNextBackoff(state.Backoff);
        var connecting = new ConnectionState.Connecting(containerId, state.Failures, backoff, state.Samples);
        var progress = new DockerMonitorProgress.Connecting(containerName, state.Failures);
        IReadOnlyList<MonitorAction> actions = [new MonitorAction.Report(progress)];
        return new MonitorStep.KeepMonitoring(connecting, actions);
    }

    private static MonitorStep Complete(SampleCount samples, ContainerName containerName)
    {
        var completed = new DockerMonitorProgress.MonitoringCompleted(containerName, samples);
        IReadOnlyList<MonitorAction> actions = [new MonitorAction.Report(completed)];
        return new MonitorStep.StopMonitoring(actions);
    }
}
