using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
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
    private readonly TimeSpan _samplingInterval;
    private readonly ILogger<ProcessMonitor> _logger;
    private readonly TaskCompletionSource<MonitoringRequest> _request = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _firstSample = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly ConcurrentQueue<ProcessMetrics> _metrics = new();

    /// <summary>
    /// Creates a monitor that samples every <paramref name="samplingInterval"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">When <paramref name="samplingInterval"/> is not positive.</exception>
    public ProcessMonitor(TimeSpan samplingInterval, ILogger<ProcessMonitor> logger)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(samplingInterval, TimeSpan.Zero);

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

        reportProgress(new ProcessMonitorProgress.MonitoringRequested(processId));
        _request.TrySetResult(new MonitoringRequest(processId, reportProgress));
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

        MonitoringRequest request;
        try
        {
            request = await _request.Task.WaitAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("ProcessMonitor stopped before StartMonitoringAsync() was called");
            return;
        }

        await MonitorAsync(request, stoppingToken);
    }

    private async Task MonitorAsync(MonitoringRequest request, CancellationToken stoppingToken)
    {
        try
        {
            var process = OpenProcess(request.ProcessId);
            await process.Match(
                some => SampleUntilStoppedAsync(some.Value, request, stoppingToken),
                none => ReportProcessNotFound(request));
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("ProcessMonitor cancelled");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ProcessMonitor failed");
            _firstSample.TrySetException(ex);
            throw;
        }
        finally
        {
            _firstSample.TrySetResult();

            var count = SampleCount.FromInt(_metrics.Count);
            _logger.LogInformation("ProcessMonitor completed: {Count} samples collected", count);
            request.ReportProgress(new ProcessMonitorProgress.MonitoringStopped(request.ProcessId, count));
        }
    }

    private async Task SampleUntilStoppedAsync(Process process, MonitoringRequest request, CancellationToken stoppingToken)
    {
        using var _ = process;

        var commandLine = ReadCommandLine(request.ProcessId);
        var processName = ServiceName.FromCommandLine(process.ProcessName, commandLine);
        _logger.LogInformation("Monitoring process: {ProcessName} (PID: {ProcessId})", processName, request.ProcessId);

        Option<CpuSample> previousCpu = new Option<CpuSample>.Some(ReadCpu(process));
        using var timer = new PeriodicTimer(_samplingInterval);

        while (previousCpu.IsSome && await timer.WaitForNextTickAsync(stoppingToken))
        {
            var reading = ReadProcess(process);
            previousCpu = reading.Match(
                running => RecordSample(running, previousCpu.SomeValue, processName, request),
                exited => ReportProcessExited(request),
                unreadable => ReportUnreadable(unreadable, previousCpu.SomeValue, request));
        }

        _logger.LogInformation("ProcessMonitor stopping gracefully");
    }

    private Option<CpuSample> RecordSample(
        ProcessReading.Running reading,
        CpuSample previousCpu,
        string processName,
        MonitoringRequest request)
    {
        var metrics = Sampling.ToProcessMetrics(
            reading,
            previousCpu,
            request.ProcessId,
            processName,
            Environment.ProcessorCount);

        _metrics.Enqueue(metrics);
        var count = SampleCount.FromInt(_metrics.Count);

        if (_firstSample.TrySetResult())
        {
            request.ReportProgress(new ProcessMonitorProgress.FirstSampleCollected(request.ProcessId, count));
        }

        request.ReportProgress(new ProcessMonitorProgress.SampleCollected(request.ProcessId, count));

        return new Option<CpuSample>.Some(reading.Cpu);
    }

    private Option<CpuSample> ReportProcessExited(MonitoringRequest request)
    {
        _logger.LogWarning("Process {ProcessId} has exited", request.ProcessId);
        var count = SampleCount.FromInt(_metrics.Count);
        request.ReportProgress(new ProcessMonitorProgress.ProcessExited(request.ProcessId, count));

        return new Option<CpuSample>.None();
    }

    private Option<CpuSample> ReportUnreadable(
        ProcessReading.Unreadable reading,
        CpuSample previousCpu,
        MonitoringRequest request)
    {
        _logger.LogError(reading.Error, "Error sampling process {ProcessId}", request.ProcessId);

        return new Option<CpuSample>.Some(previousCpu);
    }

    private Task ReportProcessNotFound(MonitoringRequest request)
    {
        _logger.LogError("Process {ProcessId} not found", request.ProcessId);
        request.ReportProgress(new ProcessMonitorProgress.ProcessNotFound(request.ProcessId));

        return Task.CompletedTask;
    }

    private static Option<Process> OpenProcess(ProcessId processId)
    {
        try
        {
            return new Option<Process>.Some(Process.GetProcessById(processId.Value));
        }
        catch (ArgumentException)
        {
            return new Option<Process>.None();
        }
    }

    private static ProcessReading ReadProcess(Process process)
    {
        try
        {
            if (process.HasExited)
            {
                return new ProcessReading.Exited();
            }

            process.Refresh();

            return new ProcessReading.Running(ReadCpu(process), process.WorkingSet64, process.Threads.Count);
        }
        catch (InvalidOperationException)
        {
            return new ProcessReading.Exited();
        }
        catch (Exception ex)
        {
            return new ProcessReading.Unreadable(ex);
        }
    }

    private static CpuSample ReadCpu(Process process) =>
        new(process.TotalProcessorTime, DateTimeOffset.UtcNow);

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
