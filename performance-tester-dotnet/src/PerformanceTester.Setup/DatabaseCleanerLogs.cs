using Microsoft.Extensions.Logging;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Setup;

/// <summary>The log events of <see cref="DatabaseCleaner"/>.</summary>
internal static partial class DatabaseCleanerLogs
{
    [LoggerMessage(Level = LogLevel.Information, Message = "=== Clearing database: {DatabaseName} ===")]
    public static partial void LogClearing(this ILogger logger, DatabaseName databaseName);

    [LoggerMessage(Level = LogLevel.Debug, Message = "No tables found (normal for an empty database)")]
    public static partial void LogNoTables(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Attempt {Attempt}/{MaxAttempts} to clear the database failed, trying again in {RetryDelaySeconds} s: {Reason}")]
    public static partial void LogAttemptRetried(this ILogger logger, int attempt, int maxAttempts, double retryDelaySeconds, string reason);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Executing: {Statement}")]
    public static partial void LogExecuting(this ILogger logger, string statement);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Truncated {TableCount} tables")]
    public static partial void LogTruncated(this ILogger logger, int tableCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "✓ Database {DatabaseName} cleared successfully")]
    public static partial void LogCleared(this ILogger logger, DatabaseName databaseName);
}
