using Microsoft.Extensions.Logging;
using PerformanceTester.ApiLoadTesting.ValueObjects;

namespace PerformanceTester.ApiLoadTesting;

/// <summary>The log events of <see cref="ApiLoadTester"/>.</summary>
internal static partial class ApiLoadTesterLogs
{
    [LoggerMessage(Level = LogLevel.Information, Message = "=== Starting API test: {Method} {Url}, duration: {Duration}, VUs: {VirtualUsers}, maxConsecutiveFailures: {FailureLimit} ===")]
    public static partial void LogTestStarting(this ILogger logger, string method, TargetUrl url, LoadDuration duration, VirtualUsers virtualUsers, ConsecutiveFailureLimit failureLimit);

    [LoggerMessage(Level = LogLevel.Information, Message = "Test completed: {TotalRequests} requests, {FailedRequests} failed")]
    public static partial void LogTestCompleted(this ILogger logger, RequestCount totalRequests, RequestCount failedRequests);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Test aborted: {TotalRequests} requests, {FailedRequests} failed, reason: {Reason}")]
    public static partial void LogTestAborted(this ILogger logger, RequestCount totalRequests, RequestCount failedRequests, string reason);

    [LoggerMessage(Level = LogLevel.Debug, Message = "k6 found: {Path}")]
    public static partial void LogK6Found(this ILogger logger, string path);

    [LoggerMessage(Level = LogLevel.Information, Message = "Generated k6 script: {Path}")]
    public static partial void LogScriptWritten(this ILogger logger, string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Couldn't delete the k6 script: {Path}")]
    public static partial void LogScriptNotDeleted(this ILogger logger, Exception exception, string path);

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting k6: k6 run --quiet --summary-mode=disabled --out json=- {Path}")]
    public static partial void LogK6Starting(this ILogger logger, string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{UnreadableLines} lines of k6's output couldn't be read: their measurements, perhaps requests, are missing from the results")]
    public static partial void LogOutputUnreadable(this ILogger logger, int unreadableLines);

    [LoggerMessage(Level = LogLevel.Information, Message = "k6 exited with code {ExitCode}")]
    public static partial void LogK6Exited(this ILogger logger, int exitCode);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Unreadable k6 output line: {Line}")]
    public static partial void LogUnreadableLine(this ILogger logger, string line);

    [LoggerMessage(Level = LogLevel.Debug, Message = "k6: {Line}")]
    public static partial void LogK6ErrorLine(this ILogger logger, string line);
}
