using Microsoft.Extensions.Logging;
using PerformanceTester.DockerMonitoring.ValueObjects;

namespace PerformanceTester.DockerMonitoring.Monitoring;

/// <summary>The log events of <see cref="ContainerMonitor"/>.</summary>
internal static partial class ContainerMonitorLogs
{
    [LoggerMessage(Level = LogLevel.Debug, Message = "Warming up Docker API for container {ContainerName}...")]
    public static partial void LogWarmingUp(this ILogger logger, ContainerName containerName);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Docker API warmup complete for container {ContainerName}")]
    public static partial void LogWarmedUp(this ILogger logger, ContainerName containerName);

    [LoggerMessage(Level = LogLevel.Information, Message = "Docker monitor completed for container {ContainerName}: {SampleCount} samples")]
    public static partial void LogMonitoringCompleted(this ILogger logger, ContainerName containerName, int sampleCount);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to resolve container {ContainerName}: {Reason}")]
    public static partial void LogResolveFailed(this ILogger logger, ContainerName containerName, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Stream failed for container {ContainerName}, retrying in {RetrySeconds:F1}s (retry {Attempt}/{MaxAttempts})")]
    public static partial void LogStreamFailed(this ILogger logger, Exception exception, ContainerName containerName, double retrySeconds, AttemptCount attempt, AttemptCount maxAttempts);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Stream ended for container {ContainerName}, retrying in {RetrySeconds:F1}s (retry {Attempt}/{MaxAttempts})")]
    public static partial void LogStreamEnded(this ILogger logger, ContainerName containerName, double retrySeconds, AttemptCount attempt, AttemptCount maxAttempts);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Container {ContainerName} not found when reconnecting ({Reason}), retrying in {RetrySeconds:F1}s (retry {Attempt}/{MaxAttempts})")]
    public static partial void LogNotFoundOnReconnect(this ILogger logger, ContainerName containerName, string reason, double retrySeconds, AttemptCount attempt, AttemptCount maxAttempts);

    [LoggerMessage(Level = LogLevel.Error, Message = "Streaming failed permanently for container {ContainerName} after {Attempts} failed attempts in a row")]
    public static partial void LogGaveUp(this ILogger logger, ContainerName containerName, AttemptCount attempts);
}
