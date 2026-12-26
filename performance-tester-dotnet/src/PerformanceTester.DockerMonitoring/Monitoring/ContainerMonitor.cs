using Microsoft.Extensions.Logging;
using PerformanceTester.DockerMonitoring.Stats;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.DockerMonitoring.Monitoring;

/// <summary>
/// Monitors one container: the shell around <see cref="ConnectionDecider"/>. Each turn of its loop observes what
/// the current state calls for, lets the decider choose the next step, and carries out the actions it returned.
/// </summary>
internal sealed partial class ContainerMonitor
{
    [LoggerMessage(Level = LogLevel.Debug, Message = "Warming up Docker API for container {ContainerName}...")]
    private partial void LogWarmingUp(ContainerName containerName);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Docker API warmup complete for container {ContainerName}")]
    private partial void LogWarmedUp(ContainerName containerName);

    [LoggerMessage(Level = LogLevel.Information, Message = "Docker monitor completed for container {ContainerName}: {SampleCount} samples")]
    private partial void LogMonitoringCompleted(ContainerName containerName, int sampleCount);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to resolve container {ContainerName}: {Reason}")]
    private partial void LogResolveFailed(ContainerName containerName, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Stream failed for container {ContainerName}, retrying in {RetrySeconds:F1}s (retry {Attempt}/{MaxAttempts})")]
    private partial void LogStreamFailed(Exception exception, ContainerName containerName, double retrySeconds, AttemptCount attempt, AttemptCount maxAttempts);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Stream ended for container {ContainerName}, retrying in {RetrySeconds:F1}s (retry {Attempt}/{MaxAttempts})")]
    private partial void LogStreamEnded(ContainerName containerName, double retrySeconds, AttemptCount attempt, AttemptCount maxAttempts);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Container {ContainerName} not found when reconnecting ({Reason}), retrying in {RetrySeconds:F1}s (retry {Attempt}/{MaxAttempts})")]
    private partial void LogNotFoundOnReconnect(ContainerName containerName, string reason, double retrySeconds, AttemptCount attempt, AttemptCount maxAttempts);

    [LoggerMessage(Level = LogLevel.Error, Message = "Streaming failed permanently for container {ContainerName} after {Attempts} failed attempts in a row")]
    private partial void LogGaveUp(ContainerName containerName, AttemptCount attempts);

    private readonly ContainerName _containerName;
    private readonly DockerStatsClient _client;
    private readonly ILogger _logger;
    private static readonly Result<Unit, string> Sampled = new Result<Unit, string>.Success(Unit.Value);

    public ContainerMonitor(ContainerName containerName, DockerStatsClient client, ILogger logger)
    {
        _containerName = containerName;
        _client = client;
        _logger = logger;
    }

    /// <summary>The container this monitor watches.</summary>
    public ContainerName ContainerName => _containerName;

    /// <summary>
    /// Resolves the container and reads one snapshot, so the slow first Docker API call (about 2–3 s) happens
    /// before measuring starts. Failures are ignored: monitoring resolves the container again anyway.
    /// </summary>
    public async Task WarmUpAsync(CancellationToken ct)
    {
        LogWarmingUp(_containerName);
        var containerId = await _client.GetContainerIdAsync(_containerName, ct);
        await containerId.Match(
            found => ReadSnapshotAsync(found.Value, ct),
            notFound => Task.CompletedTask);
        LogWarmedUp(_containerName);
    }

    /// <summary>
    /// Monitors the container until <paramref name="stopping"/> is cancelled or monitoring gives up, reporting to
    /// <paramref name="reportProgress"/>. <paramref name="firstSample"/> succeeds with the first sample, and fails
    /// when monitoring ends without one (the container wasn't found, or the stream gave up).
    /// </summary>
    /// <returns>The samples, oldest first.</returns>
    public async Task<IReadOnlyList<DockerMetrics>> MonitorAsync(
        Action<DockerMonitorProgress> reportProgress,
        TaskCompletionSource<Result<Unit, string>> firstSample,
        CancellationToken stopping)
    {
        var samples = new List<DockerMetrics>();
        try
        {
            var starting = new ConnectionState.Starting();
            MonitorStep step = new MonitorStep.KeepMonitoring(starting, []);
            while (step is MonitorStep.KeepMonitoring keepMonitoring)
            {
                step = await StepAsync(keepMonitoring.State, stopping);
                var actions = step.Match(keep => keep.Actions, stop => stop.Actions);
                CarryOut(actions, reportProgress, firstSample, samples);
            }
        }
        finally
        {
            var stoppedEarly = new Result<Unit, string>.Failure(
                $"Docker monitoring of container {_containerName.Value} stopped before collecting a sample");
            firstSample.TrySetResult(stoppedEarly);
            LogMonitoringCompleted(_containerName, samples.Count);
        }

        return samples;
    }

    /// <summary>
    /// One turn: the effect the state implies (gather), then the decision. The loop carries out the actions.
    /// </summary>
    private Task<MonitorStep> StepAsync(ConnectionState state, CancellationToken stopping) =>
        state.Match(
            starting => StepFromStartingAsync(starting, stopping),
            connecting => StepFromConnectingAsync(connecting, stopping),
            streaming => StepFromStreamingAsync(streaming),
            reconnecting => StepFromReconnectingAsync(reconnecting, stopping));

    private async Task<MonitorStep> StepFromStartingAsync(ConnectionState.Starting state, CancellationToken stopping)
    {
        var resolution = await ResolveAsync(stopping);
        return ConnectionDecider.Decide(state, resolution, _containerName);
    }

    private async Task<MonitorStep> StepFromConnectingAsync(ConnectionState.Connecting state, CancellationToken stopping)
    {
        var metrics = _client.StreamMetricsAsync(state.ContainerId, _containerName, stopping);
        var stream = metrics.GetAsyncEnumerator(stopping);
        var first = await ReadNextAsync(stream);
        return ConnectionDecider.Decide(state, stream, first, _containerName);
    }

    private async Task<MonitorStep> StepFromStreamingAsync(ConnectionState.Streaming state)
    {
        var read = await ReadNextAsync(state.Stream);
        return ConnectionDecider.Decide(state, read, _containerName);
    }

    private async Task<MonitorStep> StepFromReconnectingAsync(ConnectionState.Reconnecting state, CancellationToken stopping)
    {
        var waiting = Task.Delay(state.Backoff, stopping);
        await waiting.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

        // A cancelled wait leaves the token cancelled, so resolving gives Resolution.Cancelled.
        var resolution = await ResolveAsync(stopping);
        return ConnectionDecider.Decide(state, resolution, _containerName);
    }

    private void CarryOut(
        IReadOnlyList<MonitorAction> actions,
        Action<DockerMonitorProgress> reportProgress,
        TaskCompletionSource<Result<Unit, string>> firstSample,
        List<DockerMetrics> samples)
    {
        foreach (var action in actions)
        {
            action.Match(
                recordSample => samples.Add(recordSample.Metrics),
                report => reportProgress(report.Progress),
                signalFirstSample => firstSample.TrySetResult(Sampled),
                logResolveFailed => LogResolveFailed(_containerName, logResolveFailed.Error),
                logDisconnected => logDisconnected.Error.Match(
                    error => LogStreamFailed(error.Value, _containerName, logDisconnected.RetryIn.TotalSeconds, logDisconnected.Failures, ReconnectPolicy.MaxAttempts),
                    ended => LogStreamEnded(_containerName, logDisconnected.RetryIn.TotalSeconds, logDisconnected.Failures, ReconnectPolicy.MaxAttempts)),
                logNotFoundOnReconnect => LogNotFoundOnReconnect(_containerName, logNotFoundOnReconnect.Error, logNotFoundOnReconnect.RetryIn.TotalSeconds, logNotFoundOnReconnect.Failures, ReconnectPolicy.MaxAttempts),
                logGaveUp => LogGaveUp(_containerName, logGaveUp.Attempts));
        }
    }

    private async Task ReadSnapshotAsync(ContainerId containerId, CancellationToken ct)
    {
        _ = await _client.GetSnapshotAsync(containerId, ct);
    }

    /// <summary>
    /// Resolves the container. Cancellation is a value here, not an exception.
    /// </summary>
    private async Task<Resolution> ResolveAsync(CancellationToken stopping)
    {
        var resolving = _client.GetContainerIdAsync(_containerName, stopping);
        await ((Task)resolving).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (resolving.IsCanceled)
        {
            return new Resolution.Cancelled();
        }

        var result = await resolving;
        return result.Match<Resolution>(
            found => new Resolution.Resolved(found.Value),
            notFound => new Resolution.NotFound(notFound.Error));
    }

    /// <summary>
    /// Reads the next metrics from <paramref name="stream"/>. A stream that ends, fails for a reason Docker reports,
    /// or is cancelled is closed here and becomes a value; any other error propagates.
    /// </summary>
    private static async Task<StreamRead> ReadNextAsync(IAsyncEnumerator<DockerMetrics> stream)
    {
        try
        {
            var hasNext = await stream.MoveNextAsync();
            if (hasNext)
            {
                return new StreamRead.Received(stream.Current);
            }

            await stream.DisposeAsync();
            var noError = new Option<Exception>.None();
            return new StreamRead.Dropped(noError);
        }
        catch (OperationCanceledException)
        {
            await stream.DisposeAsync();
            return new StreamRead.Cancelled();
        }
        catch (Exception ex) when (DockerStatsClient.IsDockerUnreachable(ex))
        {
            await stream.DisposeAsync();
            var error = new Option<Exception>.Some(ex);
            return new StreamRead.Dropped(error);
        }
    }
}
