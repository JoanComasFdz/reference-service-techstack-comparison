using System.Collections.Concurrent;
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
    private readonly TaskCompletionSource<Result<Unit, string>> _firstSample = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly ConcurrentQueue<DockerMetrics> _metrics = new();

    public ContainerMonitor(NonEmptyString containerName, DockerStatsClient client, ILogger logger)
    {
        _containerName = containerName;
        _client = client;
        _logger = logger;
    }

    /// <summary>The container this monitor watches.</summary>
    public NonEmptyString ContainerName => _containerName;

    /// <summary>
    /// Succeeds with the first sample; fails when monitoring ends without one (the container wasn't found, or the
    /// stream gave up).
    /// </summary>
    public Task<Result<Unit, string>> FirstSample => _firstSample.Task;

    /// <summary>The samples collected so far, oldest first.</summary>
    public IReadOnlyCollection<DockerMetrics> GetMetrics() => _metrics.ToArray();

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
    /// Monitors the container until the host stops or monitoring gives up, reporting to
    /// <paramref name="reportProgress"/>.
    /// </summary>
    public async Task MonitorAsync(Action<DockerMonitorProgress> reportProgress, CancellationToken stoppingToken)
    {
        try
        {
            var starting = new ConnectionState.Starting();
            MonitorStep step = new MonitorStep.KeepMonitoring(starting, []);
            while (step is MonitorStep.KeepMonitoring keepMonitoring)
            {
                step = await StepAsync(keepMonitoring.State, stoppingToken);
                var actions = step.Match(keep => keep.Actions, stop => stop.Actions);
                CarryOut(actions, reportProgress);
            }
        }
        catch (Exception ex)
        {
            // Unexpected: fail the caller waiting in StartMonitoringAsync instead of leaving it waiting.
            _logger.LogError(ex, "Docker monitor failed for container {ContainerName}", _containerName);
            _firstSample.TrySetException(ex);
            throw;
        }
        finally
        {
            var stoppedEarly = new Result<Unit, string>.Failure(
                $"Docker monitoring of container {_containerName.Value} stopped before collecting a sample");
            _firstSample.TrySetResult(stoppedEarly);
            _logger.LogInformation(
                "Docker monitor completed for container {ContainerName}: {Count} samples",
                _containerName,
                _metrics.Count);
        }
    }

    /// <summary>
    /// One turn: the effect the state implies (gather), then the decision. The loop carries out the actions.
    /// </summary>
    private Task<MonitorStep> StepAsync(ConnectionState state, CancellationToken stoppingToken) =>
        state.Match(
            starting => StepFromStartingAsync(starting, stoppingToken),
            connecting => StepFromConnectingAsync(connecting, stoppingToken),
            streaming => StepFromStreamingAsync(streaming),
            reconnecting => StepFromReconnectingAsync(reconnecting, stoppingToken));

    private async Task<MonitorStep> StepFromStartingAsync(ConnectionState.Starting state, CancellationToken stoppingToken)
    {
        var resolution = await ResolveAsync(stoppingToken);
        return ConnectionDecider.Decide(state, resolution, _containerName);
    }

    private async Task<MonitorStep> StepFromConnectingAsync(ConnectionState.Connecting state, CancellationToken stoppingToken)
    {
        var attempt = await ConnectAsync(state.ContainerId, stoppingToken);
        return ConnectionDecider.Decide(state, attempt, _containerName);
    }

    private async Task<MonitorStep> StepFromStreamingAsync(ConnectionState.Streaming state)
    {
        var read = await ReadNextAsync(state.Stream);
        return ConnectionDecider.Decide(state, read, _containerName);
    }

    private async Task<MonitorStep> StepFromReconnectingAsync(ConnectionState.Reconnecting state, CancellationToken stoppingToken)
    {
        var wait = await WaitToReconnectAsync(state.Backoff, stoppingToken);
        return ConnectionDecider.Decide(state, wait, _containerName);
    }

    private void CarryOut(IReadOnlyList<MonitorAction> actions, Action<DockerMonitorProgress> reportProgress)
    {
        foreach (var action in actions)
        {
            action.Match(
                recordSample => _metrics.Enqueue(recordSample.Metrics),
                report => reportProgress(report.Progress),
                signalFirstSample => _firstSample.TrySetResult(Sampled),
                invalidateContainerId => _client.InvalidateContainerId(_containerName),
                logResolveFailed => _logger.LogWarning(
                    "Failed to resolve container {ContainerName}: {Error}",
                    _containerName,
                    logResolveFailed.Error),
                logDisconnected => LogDisconnected(logDisconnected),
                logContainerNotFoundOnReconnect => _logger.LogWarning(
                    "Container {ContainerName} not found during reconnection, using the last known ID",
                    _containerName),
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

    private async Task ReadSnapshotAsync(ContainerId containerId, CancellationToken ct)
    {
        _ = await _client.GetSnapshotAsync(containerId, ct);
    }

    /// <summary>
    /// Resolves the container. Cancellation is a value here, not an exception.
    /// </summary>
    private async Task<Resolution> ResolveAsync(CancellationToken stoppingToken)
    {
        var resolving = _client.GetContainerIdAsync(_containerName, stoppingToken);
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

    private async Task<ConnectAttempt> ConnectAsync(ContainerId containerId, CancellationToken stoppingToken)
    {
        var metrics = _client.StreamMetricsAsync(containerId, _containerName, stoppingToken);
        var stream = metrics.GetAsyncEnumerator(stoppingToken);
        var first = await ReadNextAsync(stream);
        return first.Match<ConnectAttempt>(
            received => new ConnectAttempt.Connected(stream, received.Metrics),
            dropped => new ConnectAttempt.Dropped(dropped.Error),
            cancelled => new ConnectAttempt.Cancelled());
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

    /// <summary>
    /// Waits <paramref name="backoff"/>, then resolves the container again and draws the jitter for the next
    /// backoff. Cancellation is a value here, not an exception.
    /// </summary>
    private async Task<ReconnectWait> WaitToReconnectAsync(TimeSpan backoff, CancellationToken stoppingToken)
    {
        var waiting = Task.Delay(backoff, stoppingToken);
        await waiting.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (waiting.IsCanceled)
        {
            return new ReconnectWait.Cancelled();
        }

        var resolution = await ResolveAsync(stoppingToken);
        var maxJitterMilliseconds = (int)ReconnectPolicy.MaxJitter.TotalMilliseconds;
        var jitterMilliseconds = Random.Shared.Next(0, maxJitterMilliseconds);
        var jitter = TimeSpan.FromMilliseconds(jitterMilliseconds);
        return resolution.Match(
            resolved => FoundAgain(resolved.ContainerId, jitter),
            notFound => NotFoundAgain(jitter),
            cancelled => new ReconnectWait.Cancelled());
    }

    private static ReconnectWait FoundAgain(ContainerId containerId, TimeSpan jitter)
    {
        var found = new Option<ContainerId>.Some(containerId);
        return new ReconnectWait.Elapsed(found, jitter);
    }

    private static ReconnectWait NotFoundAgain(TimeSpan jitter)
    {
        var notFound = new Option<ContainerId>.None();
        return new ReconnectWait.Elapsed(notFound, jitter);
    }
}
