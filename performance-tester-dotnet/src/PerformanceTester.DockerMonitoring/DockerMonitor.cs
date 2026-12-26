using Microsoft.Extensions.Logging;
using PerformanceTester.DockerMonitoring.Monitoring;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Recordings;

namespace PerformanceTester.DockerMonitoring;

/// <summary>
/// Collects the CPU and memory usage of the RabbitMQ and PostgreSQL containers, from the stats Docker pushes.
/// </summary>
/// <remarks>
/// <see cref="StartAsync"/> starts a recording of every container; stopping it returns their samples. A dropped stream
/// is reconnected with backoff.
/// </remarks>
public sealed partial class DockerMonitor
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Docker monitoring requested, waiting for the first sample of each container...")]
    private partial void LogMonitoringRequested();

    [LoggerMessage(Level = LogLevel.Information, Message = "First Docker samples collected")]
    private partial void LogFirstSamplesCollected();

    private readonly IReadOnlyList<ContainerMonitor> _containers;
    private readonly ILogger<DockerMonitor> _logger;

    internal DockerMonitor(IReadOnlyList<ContainerMonitor> containers, ILogger<DockerMonitor> logger)
    {
        _containers = containers;
        _logger = logger;
    }

    /// <summary>
    /// Makes the slow first Docker API call (about 2–3 s) for every container now, so it doesn't happen while
    /// measuring. Not needed for correctness.
    /// </summary>
    public Task WarmUpAsync(CancellationToken cancellationToken = default)
    {
        var warmups = _containers.Select(container => container.WarmUpAsync(cancellationToken));
        return Task.WhenAll(warmups);
    }

    /// <summary>
    /// Starts recording every container and waits until each has its first sample. Stop the recording to get the
    /// samples of every container, each container's oldest first (<see cref="DockerMetrics.ContainerName"/> tells them
    /// apart).
    /// </summary>
    /// <param name="reportProgress">Receives what happens while monitoring, for every container.</param>
    /// <param name="cancellationToken">Stops waiting for the first samples, and the recording with it.</param>
    /// <returns>
    /// The running recording; or a failure when a container's monitoring ends without a sample (the container wasn't
    /// found, or its stream gave up), naming every such container.
    /// </returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public async Task<Result<Recording<IReadOnlyList<DockerMetrics>>, string>> StartAsync(
        Action<DockerMonitorProgress> reportProgress,
        CancellationToken cancellationToken = default)
    {
        ReportRequested(reportProgress);
        LogMonitoringRequested();
        var started = await Recording<IReadOnlyList<DockerMetrics>>.StartAsync(
            "Docker monitoring",
            (signal, stopping) => MonitorAllAsync(reportProgress, signal, stopping),
            cancellationToken);
        started.Tap(_ => LogFirstSamplesCollected());
        return started;
    }

    private void ReportRequested(Action<DockerMonitorProgress> reportProgress)
    {
        foreach (var container in _containers)
        {
            var requested = new DockerMonitorProgress.MonitoringRequested(container.ContainerName);
            reportProgress(requested);
        }
    }

    /// <summary>Monitors every container at once, until <paramref name="stopping"/> is cancelled.</summary>
    private async Task<IReadOnlyList<DockerMetrics>> MonitorAllAsync(
        Action<DockerMonitorProgress> reportProgress,
        Action<Result<Unit, string>> signalFirstSample,
        CancellationToken stopping)
    {
        var firstSamples = _containers.Select(_ => new TaskCompletionSource<Result<Unit, string>>(TaskCreationOptions.RunContinuationsAsynchronously)).ToList();
        var monitoring = _containers.Select((container, index) => container.MonitorAsync(reportProgress, firstSamples[index], stopping)).ToList();
        var signalled = SignalWhenAllSampledAsync(firstSamples, signalFirstSample);
        var samples = await Task.WhenAll(monitoring);
        await signalled;
        return samples.SelectMany(container => container).ToList();
    }

    /// <summary>
    /// Waits for every container's first sample, then signals success, or a failure naming every container that
    /// stopped without one.
    /// </summary>
    private static async Task SignalWhenAllSampledAsync(
        IReadOnlyList<TaskCompletionSource<Result<Unit, string>>> firstSamples,
        Action<Result<Unit, string>> signalFirstSample)
    {
        var waiting = firstSamples.Select(firstSample => firstSample.Task);
        var started = await Task.WhenAll(waiting);
        var errors = started
            .Select(result => result.Match(success => string.Empty, failure => failure.Error))
            .Where(error => error.Length > 0)
            .ToList();
        var all = CheckAllSampled(errors);
        signalFirstSample(all);
    }

    private static Result<Unit, string> CheckAllSampled(IReadOnlyList<string> errors)
    {
        if (errors.Count == 0)
        {
            return new Result<Unit, string>.Success(Unit.Value);
        }

        var error = string.Join("; ", errors);
        return new Result<Unit, string>.Failure(error);
    }
}
