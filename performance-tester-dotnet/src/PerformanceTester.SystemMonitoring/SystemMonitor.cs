using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.SystemMonitoring.Mach;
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
/// <see cref="StartMonitoringAsync"/> is called. It reads <c>/proc</c> on Linux and in containers, the Mach host
/// statistics on macOS, and queries the Windows host through PowerShell on Windows and from WSL2. When the host stops, it takes two final samples, so the
/// series ends with the other monitors'.
/// </remarks>
public sealed class SystemMonitor : BackgroundService
{
    private static readonly TimeSpan FinalSampleTimeout = TimeSpan.FromSeconds(15);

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
            var starting = new SamplerState.Starting();
            SamplerStep step = new SamplerStep.KeepSampling(starting, []);
            while (step is SamplerStep.KeepSampling keepSampling)
            {
                var observation = await ObserveAsync(keepSampling.State, timer, stoppingToken);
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
    /// The effect <paramref name="state"/> implies: read now (Starting), wait for the tick then read (Sampling), or
    /// read now with a fresh timeout, because the host's token is already cancelled (Finishing).
    /// </summary>
    private Task<Observation> ObserveAsync(SamplerState state, PeriodicTimer timer, CancellationToken stoppingToken) =>
        state.Match(
            starting => ReadAsync(stoppingToken),
            sampling => ReadAfterTickAsync(timer, stoppingToken),
            finishing => ReadFinalSampleAsync());

    private async Task<Observation> ReadAfterTickAsync(PeriodicTimer timer, CancellationToken stoppingToken)
    {
        var ticking = timer.WaitForNextTickAsync(stoppingToken).AsTask();
        await ((Task)ticking).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        return ticking.IsCompletedSuccessfully && ticking.Result
            ? await ReadAsync(stoppingToken)
            : new Observation.Cancelled();
    }

    private async Task<Observation> ReadFinalSampleAsync()
    {
        using var timeout = new CancellationTokenSource(FinalSampleTimeout);
        return await ReadAsync(timeout.Token);
    }

    /// <summary>
    /// Reads the system from <see cref="_source"/>. Cancellation is a value here, not an exception.
    /// </summary>
    private async Task<Observation> ReadAsync(CancellationToken cancellationToken)
    {
        var reading = _source.Match(
            proc => ReadProcAsync(cancellationToken),
            windowsHost => ReadWindowsHostAsync(windowsHost.PowerShellPath, cancellationToken),
            macHost => ReadMacHostAsync());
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

    /// <summary>Reads the Mach host statistics: three calls into the kernel, which return at once.</summary>
    private static Task<Observation> ReadMacHostAsync()
    {
        var at = DateTimeOffset.UtcNow;
        var pageSize = Environment.SystemPageSize;
        var read = from ticks in MachHost.CpuTicks()
                   from vmStatistics in MachHost.VmStatistics()
                   from totalBytes in MachHost.MemorySize()
                   from counters in MachStatistics.Cpu(ticks)
                   from memory in MachStatistics.Memory(totalBytes, pageSize, vmStatistics)
                   select ToRead(at, counters, memory);
        var observation = read.Match(
            success => success.Value,
            failure => Unreadable(failure.Error));
        return Task.FromResult(observation);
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

    private async Task<Observation> ReadWindowsHostAsync(string powerShellPath, CancellationToken cancellationToken)
    {
        var at = DateTimeOffset.UtcNow;
        var querying = RunPowerShellAsync(powerShellPath, WindowsQueries.CpuCommand, WindowsQueries.CpuTimeout, cancellationToken);
        var memoryQuerying = RunPowerShellAsync(powerShellPath, WindowsQueries.MemoryCommand, WindowsQueries.MemoryTimeout, cancellationToken);
        var cpuOutput = await querying;
        var memoryOutput = await memoryQuerying;
        var read = from cpuText in cpuOutput
                   from memoryText in memoryOutput
                   from load in WindowsQueries.ParseCpu(cpuText)
                   from memory in WindowsQueries.ParseMemory(memoryText)
                   select ToRead(at, load, memory);
        return read.Match(
            success => success.Value,
            failure => Unreadable(failure.Error));
    }

    private static Observation ToRead(DateTimeOffset at, double load, MemoryUsage memory)
    {
        var cpu = new CpuReading.Percent(load);
        return new Observation.Read(at, cpu, memory);
    }

    /// <summary>
    /// Runs <paramref name="command"/> in PowerShell, waiting at most <paramref name="timeout"/>.
    /// </summary>
    /// <returns>Its standard output, or a failure when it couldn't start, timed out, or exited with an error.</returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    private async Task<Result<string, string>> RunPowerShellAsync(
        string powerShellPath,
        string command,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = powerShellPath,
            Arguments = $"-NoProfile -Command \"{command}\"",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        using var process = new Process { StartInfo = startInfo };
        try
        {
            process.Start();
        }
        catch (Win32Exception ex)
        {
            return new Result<string, string>.Failure($"PowerShell couldn't be started at {powerShellPath}: {ex.Message}");
        }

        using var timeLimit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeLimit.CancelAfter(timeout);
        var readingOutput = process.StandardOutput.ReadToEndAsync(timeLimit.Token);
        var readingError = process.StandardError.ReadToEndAsync(timeLimit.Token);
        var exited = process.WaitForExitAsync(timeLimit.Token);
        var exiting = Task.WhenAll(readingOutput, readingError, exited);
        await exiting.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (exiting.IsCanceled)
        {
            StopTimedOut(process);
            cancellationToken.ThrowIfCancellationRequested();
            var message = string.Create(CultureInfo.InvariantCulture, $"A PowerShell query timed out after {timeout.TotalSeconds}s");
            return new Result<string, string>.Failure(message);
        }

        // Anything other than cancellation is unexpected: let it propagate.
        await exiting;
        return process.ExitCode == 0
            ? new Result<string, string>.Success(readingOutput.Result)
            : new Result<string, string>.Failure($"A PowerShell query exited with {process.ExitCode}: {readingError.Result.Trim()}");
    }

    private void StopTimedOut(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException ex)
        {
            // It exited between the timeout and the kill: nothing left to stop.
            _logger.LogDebug(ex, "PowerShell exited before it could be stopped");
        }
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
                logReadFailed => LogReadFailed(logReadFailed.Reason),
                logFinalSampleSkipped => LogFinalSampleSkipped());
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

    private Unit LogFinalSampleSkipped()
    {
        _logger.LogDebug("A final system sample couldn't be read in time; stopping");
        return Unit.Value;
    }
}
