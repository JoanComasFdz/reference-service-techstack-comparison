using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PerformanceTester.DockerMonitoring.Monitoring;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.DockerMonitoring;

/// <summary>
/// Collects the CPU and memory usage of the RabbitMQ and PostgreSQL containers, from the stats Docker pushes.
/// </summary>
/// <remarks>
/// The host starts this service; it waits until <see cref="StartMonitoringAsync"/> is called, then monitors every
/// container until the host stops. A dropped stream is reconnected with backoff. Read the samples with
/// <see cref="GetMetrics"/> once the host has stopped.
/// </remarks>
public sealed class DockerMonitor : BackgroundService
{
    private readonly IReadOnlyList<ContainerMonitor> _containers;
    private readonly ILogger<DockerMonitor> _logger;
    private readonly TaskCompletionSource<Action<DockerMonitorProgress>> _request = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal DockerMonitor(IReadOnlyList<ContainerMonitor> containers, ILogger<DockerMonitor> logger)
    {
        _containers = containers;
        _logger = logger;
    }

    /// <summary>
    /// Makes the slow first Docker API call (about 2–3 s) for every container now, so it doesn't happen while
    /// measuring. Not needed for correctness.
    /// </summary>
    public Task WarmupAsync(CancellationToken cancellationToken = default)
    {
        var warmups = _containers.Select(container => container.WarmupAsync(cancellationToken));
        return Task.WhenAll(warmups);
    }

    /// <summary>
    /// Starts monitoring every container and waits until each has its first sample. Fails when a container's
    /// monitoring ends without one (the container wasn't found, or its stream gave up), naming every such container.
    /// A second call is ignored and succeeds.
    /// </summary>
    /// <param name="reportProgress">Receives what happens while monitoring, for every container.</param>
    /// <param name="cancellationToken">Stops waiting for the first samples; monitoring goes on.</param>
    public async Task<Result<Unit, string>> StartMonitoringAsync(
        Action<DockerMonitorProgress> reportProgress,
        CancellationToken cancellationToken = default)
    {
        if (_request.Task.IsCompleted)
        {
            _logger.LogWarning("StartMonitoringAsync called again, Docker monitoring is already active");
            return new Result<Unit, string>.Success(Unit.Value);
        }

        foreach (var container in _containers)
        {
            var requested = new DockerMonitorProgress.MonitoringRequested(container.ContainerName);
            reportProgress(requested);
        }

        _request.TrySetResult(reportProgress);
        _logger.LogInformation("Docker monitoring requested, waiting for the first sample of each container...");

        var firstSamples = _containers.Select(container => container.FirstSample);
        var started = await Task.WhenAll(firstSamples).WaitAsync(cancellationToken);
        var errors = started
            .Select(result => result.Match(success => string.Empty, failure => failure.Error))
            .Where(error => error.Length > 0)
            .ToList();
        if (errors.Count > 0)
        {
            var error = string.Join("; ", errors);
            _logger.LogError("Docker monitoring failed: {Error}", error);
            return new Result<Unit, string>.Failure(error);
        }

        _logger.LogInformation("First Docker samples collected");
        return new Result<Unit, string>.Success(Unit.Value);
    }

    /// <summary>
    /// Returns the samples collected so far for <paramref name="containerName"/>, oldest first.
    /// </summary>
    /// <exception cref="InvalidOperationException">When the container isn't monitored.</exception>
    public IReadOnlyCollection<DockerMetrics> GetMetrics(NonEmptyString containerName)
    {
        var container = _containers.Single(candidate => candidate.ContainerName.Value == containerName.Value);
        return container.GetMetrics();
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("DockerMonitor started, waiting for StartMonitoringAsync()...");

        var request = await WaitForRequestAsync(stoppingToken);
        await request.Match(
            some => MonitorAllAsync(some.Value, stoppingToken),
            none => LogStoppedBeforeRequest());
    }

    private Task MonitorAllAsync(Action<DockerMonitorProgress> reportProgress, CancellationToken stoppingToken)
    {
        var monitoring = _containers.Select(container => container.MonitorAsync(reportProgress, stoppingToken));
        return Task.WhenAll(monitoring);
    }

    private Task LogStoppedBeforeRequest()
    {
        _logger.LogInformation("DockerMonitor stopped before StartMonitoringAsync() was called");
        return Task.CompletedTask;
    }

    /// <summary>
    /// Waits for <see cref="StartMonitoringAsync"/>. Returns <c>None</c> when the host stops first.
    /// Cancellation is a value here, not an exception.
    /// </summary>
    private async Task<Option<Action<DockerMonitorProgress>>> WaitForRequestAsync(CancellationToken stoppingToken)
    {
        var waiting = _request.Task.WaitAsync(stoppingToken);
        await ((Task)waiting).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        return waiting.IsCompletedSuccessfully
            ? new Option<Action<DockerMonitorProgress>>.Some(waiting.Result)
            : new Option<Action<DockerMonitorProgress>>.None();
    }
}
