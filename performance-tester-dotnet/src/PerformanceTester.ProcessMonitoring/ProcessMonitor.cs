using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.ProcessMonitoring.CommandLines;
using PerformanceTester.ProcessMonitoring.Sampling;
using PerformanceTester.ProcessMonitoring.ValueObjects;

namespace PerformanceTester.ProcessMonitoring;

/// <summary>
/// Samples the CPU, memory and thread count of one process at a fixed interval.
/// </summary>
/// <remarks>
/// The host starts this service before the process to monitor is known. It waits until
/// <see cref="StartMonitoringAsync"/> names the process, then samples on every tick until the
/// host stops or the process exits. Read the samples with <see cref="GetMetrics"/> once the host
/// has stopped.
/// </remarks>
public sealed class ProcessMonitor : BackgroundService
{
    private readonly SamplingInterval _samplingInterval;
    private readonly ILogger<ProcessMonitor> _logger;
    private readonly TaskCompletionSource<MonitoringRequest> _request = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _firstSample = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private const double BytesPerMegabyte = 1024.0 * 1024.0;

    private readonly ConcurrentQueue<ProcessMetrics> _metrics = new();

    /// <summary>
    /// Creates a monitor that samples every <paramref name="samplingInterval"/>.
    /// </summary>
    public ProcessMonitor(SamplingInterval samplingInterval, ILogger<ProcessMonitor> logger)
    {
        _samplingInterval = samplingInterval;
        _logger = logger;
    }

    /// <summary>
    /// Starts monitoring <paramref name="processId"/> and waits until the first sample is collected,
    /// or until monitoring ends without one. A second call is ignored.
    /// </summary>
    /// <param name="processId">The process to monitor.</param>
    /// <param name="reportProgress">Receives what happens while monitoring.</param>
    /// <param name="cancellationToken">Stops waiting for the first sample; monitoring goes on.</param>
    public async Task StartMonitoringAsync(
        ProcessId processId,
        Action<ProcessMonitorProgress> reportProgress,
        CancellationToken cancellationToken = default)
    {
        if (_request.Task.IsCompleted)
        {
            _logger.LogWarning(
                "StartMonitoringAsync called again, monitoring already active for process {ProcessId}",
                _request.Task.Result.ProcessId);
            return;
        }

        var requested = new ProcessMonitorProgress.MonitoringRequested(processId);
        var request = new MonitoringRequest(processId, reportProgress);
        reportProgress(requested);
        _request.TrySetResult(request);
        _logger.LogInformation("Monitoring requested for PID {ProcessId}, waiting for first sample...", processId);

        await _firstSample.Task.WaitAsync(cancellationToken);
        _logger.LogInformation("First sample collected for PID {ProcessId}", processId);
    }

    /// <summary>
    /// Returns the samples collected so far, oldest first.
    /// </summary>
    public IReadOnlyCollection<ProcessMetrics> GetMetrics() => _metrics.ToArray();

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("ProcessMonitor started, waiting for StartMonitoringAsync()...");

        var request = await WaitForRequestAsync(stoppingToken);
        await request.Match(
            some => MonitorAsync(some.Value, stoppingToken),
            none => LogStoppedBeforeRequest());
    }

    private async Task MonitorAsync(MonitoringRequest request, CancellationToken stoppingToken)
    {
        try
        {
            var process = OpenProcess(request.ProcessId);
            await process.Match(
                some => SampleAsync(some.Value, request, stoppingToken),
                none => ReportProcessNotFound(request));
        }
        catch (Exception ex)
        {
            // Unexpected: fail the caller waiting in StartMonitoringAsync instead of leaving it waiting.
            _logger.LogError(ex, "ProcessMonitor failed");
            _firstSample.TrySetException(ex);
            throw;
        }
        finally
        {
            _firstSample.TrySetResult();

            // A count of stored samples is never negative.
            var count = SampleCount.Parse(_metrics.Count).OrThrow();
            _logger.LogInformation("ProcessMonitor completed: {Count} samples collected", count);
            var stopped = new ProcessMonitorProgress.MonitoringStopped(request.ProcessId, count);
            request.ReportProgress(stopped);
        }
    }

    /// <summary>
    /// The sampling loop. Each step: observe what the state calls for, let <see cref="Sampler"/> decide,
    /// carry out the actions it returned.
    /// </summary>
    private async Task SampleAsync(Process process, MonitoringRequest request, CancellationToken stoppingToken)
    {
        using var _ = process;
        using var timer = new PeriodicTimer(_samplingInterval.Value);

        var commandLine = ReadCommandLine(request.ProcessId);
        // A process name made only of control characters is cleaned to nothing: the service is then "unknown".
        var operatingSystemName = ServiceName.Parse(process.ProcessName).Match(parsed => parsed.Value, _ => ServiceName.Unknown);
        // The operating system never reports fewer than one processor.
        var cpuCount = CpuCount.Parse(Environment.ProcessorCount).OrThrow();
        var processName = ServiceName.FromCommandLine(operatingSystemName, commandLine);
        var target = new SamplingTarget(request.ProcessId, processName, cpuCount);
        _logger.LogInformation("Monitoring process: {ProcessName} (PID: {ProcessId})", processName, request.ProcessId);

        var starting = new SamplerState.Starting();
        SamplerStep step = new SamplerStep.KeepSampling(starting, []);
        while (step is SamplerStep.KeepSampling keepSampling)
        {
            var observation = await ObserveAsync(keepSampling.State, process, timer, stoppingToken);
            step = Sampler.Decide(keepSampling.State, observation, target);
            var actions = step.Match(keep => keep.Actions, stop => stop.Actions);
            CarryOut(actions, request);
        }

        _logger.LogInformation("Sampling ended for PID {ProcessId}", request.ProcessId);
    }

    private void CarryOut(IReadOnlyList<SamplerAction> actions, MonitoringRequest request)
    {
        foreach (var action in actions)
        {
            action.Match(
                recordSample => _metrics.Enqueue(recordSample.Metrics),
                report => request.ReportProgress(report.Progress),
                signalFirstSample => _firstSample.TrySetResult(),
                logProcessExited => _logger.LogWarning("Process {ProcessId} has exited", logProcessExited.ProcessId),
                logReadFailed => _logger.LogError(logReadFailed.Error, "Error reading process {ProcessId}", logReadFailed.ProcessId));
        }
    }

    private Task ReportProcessNotFound(MonitoringRequest request)
    {
        _logger.LogError("Process {ProcessId} not found", request.ProcessId);
        var notFound = new ProcessMonitorProgress.ProcessNotFound(request.ProcessId);
        request.ReportProgress(notFound);

        return Task.CompletedTask;
    }

    private Task LogStoppedBeforeRequest()
    {
        _logger.LogInformation("ProcessMonitor stopped before StartMonitoringAsync() was called");

        return Task.CompletedTask;
    }

    /// <summary>
    /// Waits for <see cref="StartMonitoringAsync"/>. Returns <c>None</c> when the host stops first.
    /// Cancellation is a value here, not an exception.
    /// </summary>
    private async Task<Option<MonitoringRequest>> WaitForRequestAsync(CancellationToken stoppingToken)
    {
        var waiting = _request.Task.WaitAsync(stoppingToken);
        await ((Task)waiting).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

        return waiting.IsCompletedSuccessfully
            ? new Option<MonitoringRequest>.Some(waiting.Result)
            : new Option<MonitoringRequest>.None();
    }

    /// <summary>
    /// The effect each state implies: <c>Starting</c> reads now, <c>Sampling</c> waits for the next tick first.
    /// </summary>
    private static Task<Observation> ObserveAsync(
        SamplerState state,
        Process process,
        PeriodicTimer timer,
        CancellationToken stoppingToken) =>
        state.Match(
            starting => ObserveNow(process),
            sampling => ObserveAfterTickAsync(process, timer, stoppingToken));

    private static Task<Observation> ObserveNow(Process process)
    {
        var observation = Observe(process);
        return Task.FromResult(observation);
    }

    private static async Task<Observation> ObserveAfterTickAsync(
        Process process,
        PeriodicTimer timer,
        CancellationToken stoppingToken)
    {
        var ticked = await WaitForTickAsync(timer, stoppingToken);
        return ticked ? Observe(process) : new Observation.Cancelled();
    }

    /// <summary>
    /// Waits for the next tick. Returns <c>false</c> when the host stops: cancellation is a value here,
    /// not an exception.
    /// </summary>
    private static async Task<bool> WaitForTickAsync(PeriodicTimer timer, CancellationToken stoppingToken)
    {
        var tick = timer.WaitForNextTickAsync(stoppingToken).AsTask();
        await ((Task)tick).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

        return tick.IsCompletedSuccessfully && tick.Result;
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
            var cpu = new CpuSample(process.TotalProcessorTime, DateTimeOffset.UtcNow);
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

    /// <summary>
    /// The process's command line: from <c>/proc</c> on Linux, from <c>ps</c> on macOS. Empty when it can't be read.
    /// </summary>
    private static IReadOnlyList<string> ReadCommandLine(ProcessId processId) =>
        OperatingSystem.IsMacOS() ? ReadCommandLineFromPs(processId) : ReadProcCmdline(processId);

    private static IReadOnlyList<string> ReadCommandLineFromPs(ProcessId processId)
    {
        var arguments = PsArguments.Arguments(processId.Value);
        var startInfo = new ProcessStartInfo
        {
            FileName = PsArguments.FileName,
            Arguments = arguments,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        try
        {
            using var ps = Process.Start(startInfo);
            if (ps is null)
            {
                return [];
            }

            var reading = ps.StandardOutput.ReadToEndAsync();
            if (!ps.WaitForExit(PsArguments.Timeout))
            {
                ps.Kill(entireProcessTree: true);
                return [];
            }

            return ps.ExitCode == 0 ? PsArguments.Parse(reading.Result) : [];
        }
        catch (Win32Exception)
        {
            // ps couldn't be started.
            return [];
        }
    }

    private static IReadOnlyList<string> ReadProcCmdline(ProcessId processId)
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
