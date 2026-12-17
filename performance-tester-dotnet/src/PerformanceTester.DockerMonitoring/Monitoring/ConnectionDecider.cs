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
/// <item><term>Reconnecting + Elapsed</term><description>Connect again, to the container found again or the last known one, with a longer backoff.</description></item>
/// <item><term>any + Cancelled</term><description>Stop; report MonitoringCompleted.</description></item>
/// </list>
/// </remarks>
internal static class ConnectionDecider
{
    /// <summary>Decides what follows resolving the container.</summary>
    public static MonitorStep Decide(ConnectionState.Starting state, Resolution resolution, NonEmptyString containerName) =>
        resolution.Match(
            resolved => ConnectFirstTime(resolved.ContainerId, containerName),
            notFound => StopBecauseNotFound(notFound.Error, containerName),
            cancelled => Complete(SampleCount.Zero, containerName));

    /// <summary>Decides what follows an attempt to open the stream.</summary>
    public static MonitorStep Decide(ConnectionState.Connecting state, ConnectAttempt attempt, NonEmptyString containerName) =>
        attempt.Match(
            connected => StartStreaming(state, connected, containerName),
            dropped => DisconnectWhileConnecting(state, dropped.Error, containerName),
            cancelled => Complete(state.Samples, containerName));

    /// <summary>Decides what follows reading the open stream.</summary>
    public static MonitorStep Decide(ConnectionState.Streaming state, StreamRead read, NonEmptyString containerName) =>
        read.Match(
            received => KeepStreaming(state, received.Metrics, containerName),
            dropped => DisconnectAfterStreaming(state, dropped.Error, containerName),
            cancelled => Complete(state.Samples, containerName));

    /// <summary>Decides what follows waiting to reconnect.</summary>
    public static MonitorStep Decide(ConnectionState.Reconnecting state, ReconnectWait wait, NonEmptyString containerName) =>
        wait.Match(
            elapsed => Reconnect(state, elapsed, containerName),
            cancelled => Complete(state.Samples, containerName));

    private static MonitorStep ConnectFirstTime(ContainerId containerId, NonEmptyString containerName)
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

    private static MonitorStep StopBecauseNotFound(string error, NonEmptyString containerName)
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
        ConnectAttempt.Connected connected,
        NonEmptyString containerName)
    {
        var count = state.Samples.Next();
        var isFirstSample = state.Samples.Value == 0;
        var connectedProgress = new DockerMonitorProgress.Connected(containerName);
        var sampleProgress = new DockerMonitorProgress.SampleCollected(containerName, count);
        var reportConnected = new MonitorAction.Report(connectedProgress);
        var record = new MonitorAction.RecordSample(connected.First);
        var reportSample = new MonitorAction.Report(sampleProgress);
        IReadOnlyList<MonitorAction> actions = isFirstSample
            ? [reportConnected, record, reportSample, new MonitorAction.SignalFirstSample()]
            : [reportConnected, record, reportSample];
        var streaming = new ConnectionState.Streaming(state.ContainerId, connected.Stream, count);
        return new MonitorStep.KeepMonitoring(streaming, actions);
    }

    private static MonitorStep KeepStreaming(
        ConnectionState.Streaming state,
        DockerMetrics metrics,
        NonEmptyString containerName)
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
        NonEmptyString containerName)
    {
        var failures = state.Failures.Next();
        return Disconnect(state.ContainerId, failures, state.Backoff, state.Samples, error, containerName);
    }

    private static MonitorStep DisconnectAfterStreaming(
        ConnectionState.Streaming state,
        Option<Exception> error,
        NonEmptyString containerName)
    {
        var firstFailure = AttemptCount.Zero.Next();
        return Disconnect(state.ContainerId, firstFailure, ReconnectPolicy.InitialBackoff, state.Samples, error, containerName);
    }

    private static MonitorStep Disconnect(
        ContainerId containerId,
        AttemptCount failures,
        TimeSpan backoff,
        SampleCount samples,
        Option<Exception> error,
        NonEmptyString containerName)
    {
        if (!ReconnectPolicy.CanRetry(failures))
        {
            return GiveUp(failures, containerName);
        }

        var reconnecting = new ConnectionState.Reconnecting(containerId, failures, backoff, samples);
        var disconnected = new DockerMonitorProgress.Disconnected(containerName, failures, backoff);
        IReadOnlyList<MonitorAction> actions =
        [
            new MonitorAction.InvalidateContainerId(),
            new MonitorAction.LogDisconnected(error, failures, backoff),
            new MonitorAction.Report(disconnected),
        ];
        return new MonitorStep.KeepMonitoring(reconnecting, actions);
    }

    private static MonitorStep GiveUp(AttemptCount attempts, NonEmptyString containerName)
    {
        var failed = new DockerMonitorProgress.Failed(containerName, $"Connection failed permanently after {attempts} attempts");
        IReadOnlyList<MonitorAction> actions =
        [
            new MonitorAction.LogGaveUp(attempts),
            new MonitorAction.Report(failed),
        ];
        return new MonitorStep.StopMonitoring(actions);
    }

    private static MonitorStep Reconnect(
        ConnectionState.Reconnecting state,
        ReconnectWait.Elapsed elapsed,
        NonEmptyString containerName)
    {
        var containerId = elapsed.ContainerId.Match(found => found.Value, notFound => state.ContainerId);
        var backoff = ReconnectPolicy.NextBackoff(state.Backoff, elapsed.Jitter);
        var connecting = new ConnectionState.Connecting(containerId, state.Failures, backoff, state.Samples);
        var progress = new DockerMonitorProgress.Connecting(containerName, state.Failures);
        var report = new MonitorAction.Report(progress);
        var actions = elapsed.ContainerId.Match<IReadOnlyList<MonitorAction>>(
            found => [report],
            notFound => [new MonitorAction.LogContainerNotFoundOnReconnect(), report]);
        return new MonitorStep.KeepMonitoring(connecting, actions);
    }

    private static MonitorStep Complete(SampleCount samples, NonEmptyString containerName)
    {
        var completed = new DockerMonitorProgress.MonitoringCompleted(containerName, samples);
        IReadOnlyList<MonitorAction> actions = [new MonitorAction.Report(completed)];
        return new MonitorStep.StopMonitoring(actions);
    }
}
