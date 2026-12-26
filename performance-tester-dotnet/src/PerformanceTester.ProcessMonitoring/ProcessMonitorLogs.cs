using Microsoft.Extensions.Logging;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.ProcessMonitoring.ValueObjects;

namespace PerformanceTester.ProcessMonitoring;

/// <summary>The log events of <see cref="ProcessMonitor"/>.</summary>
internal static partial class ProcessMonitorLogs
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Monitoring requested for PID {ProcessId}, waiting for first sample...")]
    public static partial void LogMonitoringRequested(this ILogger logger, ProcessId processId);

    [LoggerMessage(Level = LogLevel.Information, Message = "First sample collected for PID {ProcessId}")]
    public static partial void LogFirstSampleCollected(this ILogger logger, ProcessId processId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "PID {ProcessId} has used {CpuSeconds} s of CPU")]
    public static partial void LogCpuTimeRead(this ILogger logger, ProcessId processId, double cpuSeconds);

    [LoggerMessage(Level = LogLevel.Information, Message = "Monitoring process: {ProcessName} (PID: {ProcessId})")]
    public static partial void LogMonitoringProcess(this ILogger logger, ServiceName processName, ProcessId processId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Sampling ended for PID {ProcessId}")]
    public static partial void LogSamplingEnded(this ILogger logger, ProcessId processId);

    [LoggerMessage(Level = LogLevel.Information, Message = "ProcessMonitor completed: {SampleCount} samples collected")]
    public static partial void LogMonitoringCompleted(this ILogger logger, SampleCount sampleCount);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Process {ProcessId} has exited")]
    public static partial void LogProcessExited(this ILogger logger, ProcessId processId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Error reading process {ProcessId}")]
    public static partial void LogProcessReadFailed(this ILogger logger, Exception exception, ProcessId processId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Process {ProcessId} not found")]
    public static partial void LogProcessNotFound(this ILogger logger, ProcessId processId);
}
