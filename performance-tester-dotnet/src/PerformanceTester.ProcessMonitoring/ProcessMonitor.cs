using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Recordings;
using PerformanceTester.Infrastructure.Time;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.ProcessMonitoring.Sampling;
using PerformanceTester.ProcessMonitoring.ValueObjects;

namespace PerformanceTester.ProcessMonitoring;

/// <summary>
/// Samples the CPU, memory and thread count of one process at a fixed interval.
/// </summary>
/// <remarks>
/// <see cref="StartAsync"/> starts a recording of one process; stopping the recording returns its samples. The
/// recording also ends on its own when the process exits or can't be read, and keeps what it sampled until then.
/// <see cref="ReadCpuTime"/> reads the process's total CPU time once, for the CPU a phase used between two reads.
/// </remarks>
public sealed class ProcessMonitor
{
    private readonly SamplingInterval _samplingInterval;
    private readonly ILogger<ProcessMonitor> _logger;
    private static readonly Result<Unit, string> Sampled = new Result<Unit, string>.Success(Unit.Value);
    private const double BytesPerMegabyte = 1024.0 * 1024.0;

    /// <summary>
    /// Creates a monitor that samples every <paramref name="samplingInterval"/>.
    /// </summary>
    public ProcessMonitor(SamplingInterval samplingInterval, ILogger<ProcessMonitor> logger)
    {
        _samplingInterval = samplingInterval;
        _logger = logger;
    }

    /// <summary>
    /// Starts recording <paramref name="processId"/> and waits until the first sample is collected. Stop the recording
    /// to get the samples, oldest first.
    /// </summary>
    /// <param name="processId">The process to monitor.</param>
    /// <param name="reportProgress">Receives what happens while monitoring.</param>
    /// <param name="cancellationToken">Stops waiting for the first sample, and the recording with it.</param>
    /// <returns>
    /// The running recording; or a failure when monitoring ends without a sample (the process doesn't exist, exited or
    /// can't be read).
    /// </returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public async Task<Result<Recording<IReadOnlyList<ProcessMetrics>>, string>> StartAsync(
        ProcessId processId,
        Action<ProcessMonitorProgress> reportProgress,
        CancellationToken cancellationToken = default)
    {
        var requested = new ProcessMonitorProgress.MonitoringRequested(processId);
        reportProgress(requested);
        _logger.LogInformation("Monitoring requested for PID {ProcessId}, waiting for first sample...", processId);
        var started = await Recording<IReadOnlyList<ProcessMetrics>>.StartAsync(
            $"Process monitoring of PID {processId.Value}",
            (signal, stop) => MonitorAsync(processId, reportProgress, signal, stop),
            cancellationToken);
        started.Match(
            success => _logger.LogInformation("First sample collected for PID {ProcessId}", processId),
            failure => _logger.LogError("Process monitoring failed for PID {ProcessId}: {Error}", processId, failure.Error));
        return started;
    }

    /// <summary>
    /// The step <see cref="ReadCpuTime"/> counts in: Linux reports a process's CPU time in clock ticks of 10 ms (USER_HZ,
    /// 100 a second, fixed for /proc), Windows updates it on each timer interrupt, 15.625 ms by default. A read can be
    /// up to one step behind the CPU the process really used, so the difference of two reads can be off by up to two.
    /// </summary>
    public static TimeSpan CpuTimeResolution { get; } = OperatingSystem.IsWindows() ? TimeSpan.FromMilliseconds(15.625) : TimeSpan.FromMilliseconds(10);

    /// <summary>
    /// The CPU time <paramref name="processId"/> has used since it started, all cores together, as the operating system
    /// counts it (in steps of <see cref="CpuTimeResolution"/>). The difference between two reads is the CPU time the process used between
    /// them: exact, where an average of the samples' CPU percentages is only an estimate.
    /// </summary>
    /// <returns>The CPU time; or a failure when the process doesn't exist, has exited or can't be read.</returns>
    public Result<TimeSpan, string> ReadCpuTime(ProcessId processId)
    {
        var read = ReadTotalProcessorTime(processId);
        read.Match(
            success => _logger.LogDebug("PID {ProcessId} has used {CpuSeconds} s of CPU", processId, success.Value.TotalSeconds),
            failure => _logger.LogError("Couldn't read the CPU time of PID {ProcessId}: {Error}", processId, failure.Error));
        return read;
    }

    /// <summary>
    /// Opens the process and samples it until <paramref name="stopping"/> is cancelled or the sampling ends on its own.
    /// </summary>
    /// <returns>The samples, oldest first.</returns>
    private async Task<IReadOnlyList<ProcessMetrics>> MonitorAsync(
        ProcessId processId,
        Action<ProcessMonitorProgress> reportProgress,
        Action<Result<Unit, string>> signalFirstSample,
        CancellationToken stopping)
    {
        var samples = new List<ProcessMetrics>();
        var process = OpenProcess(processId);
        await process.Match(
            some => SampleAsync(some.Value, processId, reportProgress, signalFirstSample, samples, stopping),
            none => ReportProcessNotFound(processId, reportProgress));

        // A count of stored samples is never negative.
        var count = SampleCount.Parse(samples.Count).OrThrow();
        _logger.LogInformation("ProcessMonitor completed: {Count} samples collected", count);
        var stopped = new ProcessMonitorProgress.MonitoringStopped(processId, count);
        reportProgress(stopped);
        return samples;
    }

    /// <summary>
    /// The sampling loop. Each step: observe what the state calls for, let <see cref="Sampler"/> decide,
    /// carry out the actions it returned.
    /// </summary>
    private async Task SampleAsync(
        Process process,
        ProcessId processId,
        Action<ProcessMonitorProgress> reportProgress,
        Action<Result<Unit, string>> signalFirstSample,
        List<ProcessMetrics> samples,
        CancellationToken stopping)
    {
        using var _ = process;
        using var timer = new PeriodicTimer(_samplingInterval.Value);

        var commandLine = ReadCommandLine(processId);
        // A process name made only of control characters is cleaned to nothing: the service is then "unknown".
        var operatingSystemName = ServiceName.Parse(process.ProcessName).ValueOr(_ => ServiceName.Unknown);
        // The operating system never reports fewer than one processor.
        var cpuCount = CpuCount.Parse(Environment.ProcessorCount).OrThrow();
        var processName = ServiceName.FromCommandLine(operatingSystemName, commandLine);
        var target = new SamplingTarget(processId, processName, cpuCount);
        _logger.LogInformation("Monitoring process: {ProcessName} (PID: {ProcessId})", processName, processId);

        var starting = new SamplerState.Starting();
        SamplerStep step = new SamplerStep.KeepSampling(starting, []);
        while (step is SamplerStep.KeepSampling keepSampling)
        {
            var observation = await ObserveAsync(keepSampling.State, process, timer, stopping);
            step = Sampler.Decide(keepSampling.State, observation, target);
            var actions = step.Match(keep => keep.Actions, stop => stop.Actions);
            CarryOut(actions, reportProgress, signalFirstSample, samples);
        }

        _logger.LogInformation("Sampling ended for PID {ProcessId}", processId);
    }

    private void CarryOut(
        IReadOnlyList<SamplerAction> actions,
        Action<ProcessMonitorProgress> reportProgress,
        Action<Result<Unit, string>> signalFirstSample,
        List<ProcessMetrics> samples)
    {
        foreach (var action in actions)
        {
            action.Match(
                recordSample => samples.Add(recordSample.Metrics),
                report => reportProgress(report.Progress),
                signal => signalFirstSample(Sampled),
                logProcessExited => _logger.LogWarning("Process {ProcessId} has exited", logProcessExited.ProcessId),
                logReadFailed => _logger.LogError(logReadFailed.Error, "Error reading process {ProcessId}", logReadFailed.ProcessId));
        }
    }

    private Task ReportProcessNotFound(ProcessId processId, Action<ProcessMonitorProgress> reportProgress)
    {
        _logger.LogError("Process {ProcessId} not found", processId);
        var notFound = new ProcessMonitorProgress.ProcessNotFound(processId);
        reportProgress(notFound);

        return Task.CompletedTask;
    }

    /// <summary>
    /// The effect each state implies: <c>Starting</c> reads now, <c>Sampling</c> waits for the next tick first.
    /// </summary>
    private static Task<Observation> ObserveAsync(
        SamplerState state,
        Process process,
        PeriodicTimer timer,
        CancellationToken stopping) =>
        state.Match(
            starting => ObserveNow(process),
            sampling => ObserveAfterTickAsync(process, timer, stopping));

    private static Task<Observation> ObserveNow(Process process)
    {
        var observation = Observe(process);
        return Task.FromResult(observation);
    }

    private static async Task<Observation> ObserveAfterTickAsync(
        Process process,
        PeriodicTimer timer,
        CancellationToken stopping)
    {
        var ticked = await WaitForTickAsync(timer, stopping);
        return ticked ? Observe(process) : new Observation.Cancelled();
    }

    /// <summary>
    /// Waits for the next tick. Returns <c>false</c> when the recording stops: cancellation is a value here,
    /// not an exception.
    /// </summary>
    private static async Task<bool> WaitForTickAsync(PeriodicTimer timer, CancellationToken stopping)
    {
        var tick = await timer.WaitForNextTickAsync(stopping).AsTask().AwaitCancellationAsNoneAsync();
        return tick.ValueOr(false);
    }

    /// <summary>
    /// Reads the process. The two failures the operating system can report become values, here, once.
    /// Anything else is a bug and propagates.
    /// </summary>
    private static Observation Observe(Process process)
    {
        try
        {
            if (process.HasExited)
            {
                return new Observation.Exited();
            }

            process.Refresh();
            var cpu = new CpuSample(process.TotalProcessorTime, RunClock.UtcNow);
            // The operating system never reports negative memory or a negative thread count.
            var memory = MemoryMB.Parse(process.WorkingSet64 / BytesPerMegabyte).OrThrow();
            var threadCount = ThreadCount.Parse(process.Threads.Count).OrThrow();
            return new Observation.Running(cpu, memory, threadCount);
        }
        catch (InvalidOperationException)
        {
            // Thrown when the process exits between HasExited and the reads.
            return new Observation.Exited();
        }
        catch (Win32Exception ex)
        {
            return new Observation.Unreadable(ex);
        }
    }

    /// <summary>
    /// Reads the process's CPU time. The failures the operating system can report become values, here, once.
    /// </summary>
    private static Result<TimeSpan, string> ReadTotalProcessorTime(ProcessId processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId.Value);
            return new Result<TimeSpan, string>.Success(process.TotalProcessorTime);
        }
        catch (ArgumentException)
        {
            return new Result<TimeSpan, string>.Failure($"process {processId} not found");
        }
        catch (InvalidOperationException)
        {
            // Thrown when the process exits before its CPU time is read.
            return new Result<TimeSpan, string>.Failure($"process {processId} has exited");
        }
        catch (Win32Exception ex)
        {
            return new Result<TimeSpan, string>.Failure($"process {processId} can't be read: {ex.Message}");
        }
    }

    private static Option<Process> OpenProcess(ProcessId processId)
    {
        try
        {
            var process = Process.GetProcessById(processId.Value);
            return new Option<Process>.Some(process);
        }
        catch (ArgumentException)
        {
            return new Option<Process>.None();
        }
    }

    private static IReadOnlyList<string> ReadCommandLine(ProcessId processId)
    {
        var path = $"/proc/{processId.Value}/cmdline";
        if (!File.Exists(path))
        {
            return [];
        }

        try
        {
            return File.ReadAllText(path).Split('\0', StringSplitOptions.RemoveEmptyEntries);
        }
        catch (IOException)
        {
            return [];
        }
    }
}
