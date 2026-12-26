using Microsoft.Extensions.Logging;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.SystemMonitoring.Sampling;

namespace PerformanceTester.SystemMonitoring;

/// <summary>The log events of <see cref="SystemMonitor"/>.</summary>
internal static partial class SystemMonitorLogs
{
    [LoggerMessage(Level = LogLevel.Information, Message = "System monitoring requested, waiting for the first sample... Source: {Source}")]
    public static partial void LogMonitoringRequested(this ILogger logger, string source);

    [LoggerMessage(Level = LogLevel.Information, Message = "First system sample collected")]
    public static partial void LogFirstSampleCollected(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "SystemMonitor sampling every {IntervalMilliseconds} ms, CPU cores: {CpuCount}")]
    public static partial void LogSamplingStarted(this ILogger logger, double intervalMilliseconds, CpuCount cpuCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "SystemMonitor completed: {SampleCount} samples collected")]
    public static partial void LogMonitoringCompleted(this ILogger logger, SampleCount sampleCount);

    [LoggerMessage(Level = LogLevel.Error, Message = "SYSTEM MONITORING FAILED, stopping the system monitor: {Reason}")]
    public static partial void LogMonitoringFailed(this ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "System read failed ({FailedInARow} of {Limit} in a row), skipping it: {Reason}")]
    public static partial void LogReadSkipped(this ILogger logger, FailedReads failedInARow, FailedReads limit, string reason);
}
