using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Files;
using PerformanceTester.Infrastructure.Recordings;
using PerformanceTester.Infrastructure.Time;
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
/// <see cref="StartAsync"/> starts a recording; stopping it returns the samples. It reads <c>/proc</c> on Linux and in
/// containers, and queries the Windows host on Windows and from WSL2, through one PowerShell process that lives as
/// long as the recording.
/// </remarks>
public sealed partial class SystemMonitor
{
    [LoggerMessage(Level = LogLevel.Information, Message = "System monitoring requested, waiting for the first sample... Source: {Source}")]
    private partial void LogMonitoringRequested(string source);

    [LoggerMessage(Level = LogLevel.Information, Message = "First system sample collected")]
    private partial void LogFirstSampleCollected();

    [LoggerMessage(Level = LogLevel.Information, Message = "SystemMonitor sampling every {IntervalMilliseconds} ms, CPU cores: {CpuCount}")]
    private partial void LogSamplingStarted(double intervalMilliseconds, CpuCount cpuCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "SystemMonitor completed: {SampleCount} samples collected")]
    private partial void LogMonitoringCompleted(SampleCount sampleCount);

    [LoggerMessage(Level = LogLevel.Error, Message = "SYSTEM MONITORING FAILED, stopping the system monitor: {Reason}")]
    private partial void LogMonitoringFailed(string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "System read failed ({FailedInARow} of {Limit} in a row), skipping it: {Reason}")]
    private partial void LogReadSkipped(FailedReads failedInARow, FailedReads limit, string reason);

    private readonly SystemSource _source;
    private readonly SamplingInterval _samplingInterval;
    private readonly ILogger<SystemMonitor> _logger;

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
    /// Starts recording, and waits until the first sample is collected. Stop the recording to get the samples, oldest
    /// first.
    /// </summary>
    /// <param name="reportProgress">Receives what happens while monitoring.</param>
    /// <param name="cancellationToken">Stops waiting for the first sample, and the recording with it.</param>
    /// <returns>The running recording; or a failure, with the reason, when monitoring stopped before a sample.</returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public async Task<Result<Recording<IReadOnlyList<SystemMetrics>>, string>> StartAsync(
        Action<SystemMonitorProgress> reportProgress,
        CancellationToken cancellationToken = default)
    {
        var requested = new SystemMonitorProgress.MonitoringRequested();
        reportProgress(requested);
        var source = _source.Describe();
        LogMonitoringRequested(source);
        var started = await Recording<IReadOnlyList<SystemMetrics>>.StartAsync(
            "System monitoring",
            (signal, stopping) => MonitorAsync(reportProgress, signal, stopping),
            cancellationToken);
        started.Tap(_ => LogFirstSampleCollected());
        return started;
    }

    private async Task<IReadOnlyList<SystemMetrics>> MonitorAsync(
        Action<SystemMonitorProgress> reportProgress,
        Action<Result<Unit, string>> signalFirstSample,
        CancellationToken stopping)
    {
        LogSamplingStarted(_samplingInterval.Value.TotalMilliseconds, CpuCount);
        var samples = new List<SystemMetrics>();
        using (var timer = new PeriodicTimer(_samplingInterval.Value))
        {
            await using var powerShell = new PowerShellSession(WindowsQueries.SampleScript, _logger);
            var starting = new SamplerState.Starting(FailedReads.None);
            SamplerStep step = new SamplerStep.KeepSampling(starting, []);
            while (step is SamplerStep.KeepSampling keepSampling)
            {
                var observation = await ObserveAsync(keepSampling.State, timer, powerShell, stopping);
                step = Sampler.Decide(keepSampling.State, observation);
                var actions = step.Match(keep => keep.Actions, stop => stop.Actions);
                CarryOut(actions, reportProgress, signalFirstSample, samples);
            }
        }

        // A count of stored samples is never negative.
        var count = SampleCount.Parse(samples.Count).OrThrow();
        LogMonitoringCompleted(count);
        var stopped = new SystemMonitorProgress.MonitoringStopped(count);
        reportProgress(stopped);
        return samples;
    }

    /// <summary>
    /// The effect <paramref name="state"/> implies: read now (Starting), or wait for the tick then read (Sampling).
    /// </summary>
    private Task<Observation> ObserveAsync(
        SamplerState state,
        PeriodicTimer timer,
        PowerShellSession powerShell,
        CancellationToken stopping) =>
        state.Match(
            starting => ReadAsync(powerShell, stopping),
            sampling => ReadAfterTickAsync(timer, powerShell, stopping));

    private async Task<Observation> ReadAfterTickAsync(PeriodicTimer timer, PowerShellSession powerShell, CancellationToken stopping)
    {
        var ticked = await timer.WaitForNextTickAsync(stopping).AsTask().AwaitCancellationAsNoneAsync();
        return ticked.ValueOr(false)
            ? await ReadAsync(powerShell, stopping)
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
        var at = RunClock.UtcNow;
        var stat = await ReadFileAsync(ProcStat.Path, cancellationToken);
        var meminfo = await ReadFileAsync(ProcMeminfo.Path, cancellationToken);
        var read = from statText in stat
                   from meminfoText in meminfo
                   from counters in ProcStat.Parse(statText)
                   from memory in ProcMeminfo.Parse(meminfoText)
                   select ToRead(at, counters, memory);
        return read.ValueOr(reason => new Observation.Unreadable(reason));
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
        catch (Exception ex) when (FileErrors.IsExpected(ex))
        {
            return new Result<string, string>.Failure($"Couldn't read {path}: {ex.Message}");
        }
    }

    private static async Task<Observation> ReadWindowsHostAsync(
        PowerShellSession powerShell,
        string powerShellPath,
        CancellationToken cancellationToken)
    {
        var at = RunClock.UtcNow;
        var answer = await powerShell.AskAsync(powerShellPath, WindowsQueries.Timeout, cancellationToken);
        var read = from line in answer
                   from sample in WindowsQueries.ParseSample(line)
                   select ToRead(at, sample.Load, sample.Memory);
        return read.ValueOr(reason => new Observation.Unreadable(reason));
    }

    private static Observation ToRead(DateTimeOffset at, double load, MemoryUsage memory)
    {
        var cpu = new CpuReading.Percent(load);
        return new Observation.Read(at, cpu, memory);
    }

    private void CarryOut(
        IReadOnlyList<SamplerAction> actions,
        Action<SystemMonitorProgress> reportProgress,
        Action<Result<Unit, string>> signalFirstSample,
        List<SystemMetrics> samples)
    {
        foreach (var action in actions)
        {
            action.Match(
                recordSample => samples.Add(recordSample.Metrics),
                report => reportProgress(report.Progress),
                signal => Signal(signalFirstSample),
                failFirstSample => Fail(signalFirstSample, failFirstSample.Reason),
                logReadFailed => LogMonitoringFailed(logReadFailed.Reason),
                logReadSkipped => LogReadSkipped(logReadSkipped.FailedInARow, FailedReads.Limit, logReadSkipped.Reason));
        }
    }

    private static void Signal(Action<Result<Unit, string>> signalFirstSample)
    {
        var started = new Result<Unit, string>.Success(Unit.Value);
        signalFirstSample(started);
    }

    private static void Fail(Action<Result<Unit, string>> signalFirstSample, string reason)
    {
        var failed = new Result<Unit, string>.Failure(reason);
        signalFirstSample(failed);
    }
}
