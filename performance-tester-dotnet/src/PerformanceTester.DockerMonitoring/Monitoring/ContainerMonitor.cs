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
internal sealed class ContainerMonitor
{
    private readonly NonEmptyString _containerName;
    private readonly DockerStatsClient _client;
    private readonly ILogger _logger;
    private static readonly Result<Unit, string> Sampled = new Result<Unit, string>.Success(Unit.Value);

    public ContainerMonitor(NonEmptyString containerName, DockerStatsClient client, ILogger logger)
    {
        _containerName = containerName;
        _client = client;
        _logger = logger;
    }

    /// <summary>The container this monitor watches.</summary>
    public NonEmptyString ContainerName => _containerName;

    /// <summary>
    /// Resolves the container and reads one snapshot, so the slow first Docker API call (about 2–3 s) happens
    /// before measuring starts. Failures are ignored: monitoring resolves the container again anyway.
    /// </summary>
    public async Task WarmupAsync(CancellationToken ct)
    {
        _logger.LogDebug("Warming up Docker API for container {ContainerName}...", _containerName);
        var containerId = await _client.GetContainerIdAsync(_containerName, ct);
        await containerId.Match(
            found => ReadSnapshotAsync(found.Value, ct),
            notFound => Task.CompletedTask);
        _logger.LogDebug("Docker API warmup complete for container {ContainerName}", _containerName);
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
            _logger.LogInformation(
                "Docker monitor completed for container {ContainerName}: {Count} samples",
                _containerName,
                samples.Count);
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
                logResolveFailed => _logger.LogWarning(
                    "Failed to resolve container {ContainerName}: {Error}",
                    _containerName,
                    logResolveFailed.Error),
                logDisconnected => LogDisconnected(logDisconnected),
                logNotFoundOnReconnect => LogNotFoundOnReconnect(logNotFoundOnReconnect),
                logGaveUp => _logger.LogError(
                    "Streaming failed permanently for container {ContainerName} after {Attempts} failed attempts in a row",
                    _containerName,
                    logGaveUp.Attempts));
        }
    }

    private void LogDisconnected(MonitorAction.LogDisconnected disconnected) =>
        disconnected.Error.Match(
            error => _logger.LogWarning(
                error.Value,
                "Stream failed for container {ContainerName}, retrying in {Delay:F1}s (retry {Count}/{Max})",
                _containerName,
                disconnected.RetryIn.TotalSeconds,
                disconnected.Failures,
                ReconnectPolicy.MaxAttempts),
            ended => _logger.LogWarning(
                "Stream ended for container {ContainerName}, retrying in {Delay:F1}s (retry {Count}/{Max})",
                _containerName,
                disconnected.RetryIn.TotalSeconds,
                disconnected.Failures,
                ReconnectPolicy.MaxAttempts));

    private void LogNotFoundOnReconnect(MonitorAction.LogNotFoundOnReconnect notFound) =>
        _logger.LogWarning(
            "Container {ContainerName} not found when reconnecting ({Error}), retrying in {Delay:F1}s (retry {Count}/{Max})",
            _containerName,
            notFound.Error,
            notFound.RetryIn.TotalSeconds,
            notFound.Failures,
            ReconnectPolicy.MaxAttempts);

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
