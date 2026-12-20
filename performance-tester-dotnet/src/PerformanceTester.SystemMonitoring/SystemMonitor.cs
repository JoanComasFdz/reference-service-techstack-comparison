using System.Collections.Concurrent;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.SystemMonitoring.Platform;
using PerformanceTester.SystemMonitoring.Reading;
using PerformanceTester.SystemMonitoring.Sampling;
using PerformanceTester.SystemMonitoring.ValueObjects;

namespace PerformanceTester.SystemMonitoring;

/// <summary>
/// Samples the whole system's CPU and memory usage while the test runs, as the machine's background load next to the
/// service's own.
/// </summary>
/// <remarks>
/// A hosted service with a deferred start: the host starts it, and it waits until
/// <see cref="StartMonitoringAsync"/> is called. It reads <c>/proc</c> on Linux and in containers, and queries the
/// Windows host on Windows and from WSL2, through one PowerShell process that lives as long as the monitoring. It stops
/// when the host stops.
/// </remarks>
public sealed class SystemMonitor : BackgroundService
{
    private readonly SystemSource _source;
    private readonly SamplingInterval _samplingInterval;
    private readonly ILogger<SystemMonitor> _logger;
    private readonly ConcurrentQueue<SystemMetrics> _metrics = new();
    private readonly TaskCompletionSource<Action<SystemMonitorProgress>> _request = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<Result<Unit, string>> _firstSample = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal SystemMonitor(SystemSource source, bool isWsl2, SamplingInterval samplingInterval, ILogger<SystemMonitor> logger)
    {
        _source = source;
        IsWsl2 = isWsl2;
        _samplingInterval = samplingInterval;
        _logger = logger;
        // The runtime never reports fewer than one processor.
        CpuCount = CpuCount.Parse(Environment.ProcessorCount).OrThrow();
    }

    /// <summary>Whether the tester runs in WSL2 (whatever the source of the metrics).</summary>
    public bool IsWsl2 { get; }

    /// <summary>The logical processors the runtime reports.</summary>
    public CpuCount CpuCount { get; }

    /// <summary>
    /// Starts monitoring, and waits until the first sample is collected. A second call is ignored.
    /// </summary>
    /// <returns>A failure, with the reason, when monitoring stopped before collecting a sample.</returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public async Task<Result<Unit, string>> StartMonitoringAsync(
        Action<SystemMonitorProgress> reportProgress,
        CancellationToken cancellationToken = default)
    {
        if (!_request.TrySetResult(reportProgress))
        {
            _logger.LogWarning("StartMonitoringAsync called again, system monitoring is already active");
            return new Result<Unit, string>.Success(Unit.Value);
        }

        var requested = new SystemMonitorProgress.MonitoringRequested();
        reportProgress(requested);
        _logger.LogInformation("System monitoring requested, waiting for the first sample...");
        var started = await _firstSample.Task.WaitAsync(cancellationToken);
        _logger.LogInformation("First system sample collected");
        return started;
    }

    /// <summary>The samples collected so far, oldest first. Read them after the host has stopped.</summary>
    public IReadOnlyCollection<SystemMetrics> GetMetrics() => _metrics.ToArray();

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var source = _source.Describe();
        _logger.LogInformation("SystemMonitor started, waiting for StartMonitoringAsync()... Source: {Source}", source);
        var request = await WaitForRequestAsync(stoppingToken);
        await request.Match(
            some => MonitorAsync(some.Value, stoppingToken),
            none => LogStoppedBeforeRequest());
    }

    /// <summary>
    /// Waits for <see cref="StartMonitoringAsync"/>. <c>None</c> when the host stops first. Cancellation is a value
    /// here, not an exception.
    /// </summary>
    private async Task<Option<Action<SystemMonitorProgress>>> WaitForRequestAsync(CancellationToken stoppingToken)
    {
        var waiting = _request.Task.WaitAsync(stoppingToken);
        await ((Task)waiting).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        return waiting.IsCompletedSuccessfully
            ? new Option<Action<SystemMonitorProgress>>.Some(waiting.Result)
            : new Option<Action<SystemMonitorProgress>>.None();
    }

    private Task LogStoppedBeforeRequest()
    {
        _logger.LogInformation("SystemMonitor stopped before StartMonitoringAsync() was called");
        return Task.CompletedTask;
    }

    private async Task MonitorAsync(Action<SystemMonitorProgress> reportProgress, CancellationToken stoppingToken)
    {
        try
        {
            _logger.LogInformation(
                "SystemMonitor sampling every {Interval} ms, CPU cores: {CpuCount}",
                _samplingInterval.Value.TotalMilliseconds,
                CpuCount);
            using var timer = new PeriodicTimer(_samplingInterval.Value);
            await using var powerShell = new PowerShellSession(WindowsQueries.SampleScript, _logger);
            var starting = new SamplerState.Starting();
            SamplerStep step = new SamplerStep.KeepSampling(starting, []);
            while (step is SamplerStep.KeepSampling keepSampling)
            {
                var observation = await ObserveAsync(keepSampling.State, timer, powerShell, stoppingToken);
                step = Sampler.Decide(keepSampling.State, observation);
                var actions = step.Match(keep => keep.Actions, stop => stop.Actions);
                CarryOut(actions, reportProgress);
            }
        }
        catch (Exception ex)
        {
            // Unexpected: fail the caller waiting in StartMonitoringAsync instead of leaving it waiting.
            _logger.LogError(ex, "SystemMonitor failed");
            _firstSample.TrySetException(ex);
            throw;
        }
        finally
        {
            var stoppedEarly = new Result<Unit, string>.Failure("System monitoring stopped before collecting a sample");
            _firstSample.TrySetResult(stoppedEarly);
            // A count of stored samples is never negative.
            var count = SampleCount.Parse(_metrics.Count).OrThrow();
            _logger.LogInformation("SystemMonitor completed: {Count} samples collected", count);
            var stopped = new SystemMonitorProgress.MonitoringStopped(count);
            reportProgress(stopped);
        }
    }

    /// <summary>
    /// The effect <paramref name="state"/> implies: read now (Starting), or wait for the tick then read (Sampling).
    /// </summary>
    private Task<Observation> ObserveAsync(
        SamplerState state,
        PeriodicTimer timer,
        PowerShellSession powerShell,
        CancellationToken stoppingToken) =>
        state.Match(
            starting => ReadAsync(powerShell, stoppingToken),
            sampling => ReadAfterTickAsync(timer, powerShell, stoppingToken));

    private async Task<Observation> ReadAfterTickAsync(PeriodicTimer timer, PowerShellSession powerShell, CancellationToken stoppingToken)
    {
        var ticking = timer.WaitForNextTickAsync(stoppingToken).AsTask();
        await ((Task)ticking).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        return ticking.IsCompletedSuccessfully && ticking.Result
            ? await ReadAsync(powerShell, stoppingToken)
            : new Observation.Cancelled();
    }

    /// <summary>
    /// Reads the system from <see cref="_source"/>. Cancellation is a value here, not an exception.
    /// </summary>
    private async Task<Observation> ReadAsync(PowerShellSession powerShell, CancellationToken cancellationToken)
    {
        var reading = _source.Match(
            proc => ReadProcAsync(cancellationToken),
            windowsHost => ReadWindowsHostAsync(powerShell, windowsHost.PowerShellPath, cancellationToken));
        await ((Task)reading).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        return reading.IsCanceled ? new Observation.Cancelled() : await reading;
    }

    private static async Task<Observation> ReadProcAsync(CancellationToken cancellationToken)
    {
        var at = DateTimeOffset.UtcNow;
        var stat = await ReadFileAsync(ProcStat.Path, cancellationToken);
        var meminfo = await ReadFileAsync(ProcMeminfo.Path, cancellationToken);
        var read = from statText in stat
                   from meminfoText in meminfo
                   from counters in ProcStat.Parse(statText)
                   from memory in ProcMeminfo.Parse(meminfoText)
                   select ToRead(at, counters, memory);
        return read.Match(
            success => success.Value,
            failure => Unreadable(failure.Error));
    }

    private static Observation ToRead(DateTimeOffset at, CpuCounters counters, MemoryUsage memory)
    {
        var cpu = new CpuReading.Counters(counters);
        return new Observation.Read(at, cpu, memory);
    }

    private static async Task<Result<string, string>> ReadFileAsync(string path, CancellationToken cancellationToken)
    {
        try
        {
            var text = await File.ReadAllTextAsync(path, cancellationToken);
            return new Result<string, string>.Success(text);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new Result<string, string>.Failure($"Couldn't read {path}: {ex.Message}");
        }
    }

    private static async Task<Observation> ReadWindowsHostAsync(
        PowerShellSession powerShell,
        string powerShellPath,
        CancellationToken cancellationToken)
    {
        var at = DateTimeOffset.UtcNow;
        var answer = await powerShell.AskAsync(powerShellPath, WindowsQueries.Timeout, cancellationToken);
        var read = from line in answer
                   from sample in WindowsQueries.ParseSample(line)
                   select ToRead(at, sample.Load, sample.Memory);
        return read.Match(
            success => success.Value,
            failure => Unreadable(failure.Error));
    }

    private static Observation ToRead(DateTimeOffset at, double load, MemoryUsage memory)
    {
        var cpu = new CpuReading.Percent(load);
        return new Observation.Read(at, cpu, memory);
    }

    private static Observation Unreadable(string reason) => new Observation.Unreadable(reason);

    private void CarryOut(IReadOnlyList<SamplerAction> actions, Action<SystemMonitorProgress> reportProgress)
    {
        foreach (var action in actions)
        {
            action.Match(
                recordSample => Record(recordSample.Metrics),
                report => Report(reportProgress, report.Progress),
                signalFirstSample => Signal(),
                failFirstSample => Fail(failFirstSample.Reason),
                logReadFailed => LogReadFailed(logReadFailed.Reason));
        }
    }

    private Unit Record(SystemMetrics metrics)
    {
        _metrics.Enqueue(metrics);
        return Unit.Value;
    }

    private static Unit Report(Action<SystemMonitorProgress> reportProgress, SystemMonitorProgress progress)
    {
        reportProgress(progress);
        return Unit.Value;
    }

    private Unit Signal()
    {
        var started = new Result<Unit, string>.Success(Unit.Value);
        _firstSample.TrySetResult(started);
        return Unit.Value;
    }

    private Unit Fail(string reason)
    {
        var failed = new Result<Unit, string>.Failure(reason);
        _firstSample.TrySetResult(failed);
        return Unit.Value;
    }

    private Unit LogReadFailed(string reason)
    {
        _logger.LogError("SYSTEM MONITORING FAILED, stopping the system monitor: {Reason}", reason);
        return Unit.Value;
    }
}
