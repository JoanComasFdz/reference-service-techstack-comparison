using System.Net.NetworkInformation;
using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Commands;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Setup.Polling;
using PerformanceTester.Setup.ProcessFinding;

namespace PerformanceTester.Setup;

/// <summary>
/// Finds the process of the service under test: the one listening on its port.
/// </summary>
public sealed partial class ServiceDiscovery
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Searching for service on port {Port} (timeout: {TimeoutSeconds}s)")]
    private partial void LogSearching(Port port, double timeoutSeconds);

    [LoggerMessage(Level = LogLevel.Debug, Message = "The query found no process: {Reason}")]
    private partial void LogQueryFoundNothing(string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "Found service on port {Port}: PID {ProcessId}")]
    private partial void LogServiceFound(Port port, ProcessId processId);

    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan QueryTimeout = TimeSpan.FromSeconds(5);

    private readonly SupportedPlatform _platform;
    private readonly CommandRunner _commands;
    private readonly ILogger<ServiceDiscovery> _logger;

    internal ServiceDiscovery(SupportedPlatform platform, CommandRunner commands, ILogger<ServiceDiscovery> logger)
    {
        _platform = platform;
        _commands = commands;
        _logger = logger;
    }

    /// <summary>
    /// Waits up to <paramref name="timeout"/> for a process to listen on <paramref name="port"/>, checking every
    /// second, and returns its ID.
    /// </summary>
    /// <returns>The process ID, or a failure when no process listened on the port in time.</returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public async Task<Result<ProcessId, string>> FindProcessIdAsync(
        Port port,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        LogSearching(port, timeout.TotalSeconds);
        var maxAttempts = Retry.CountAttemptsWithin(timeout, CheckInterval);
        var found = await Retry.RunUntilSuccessAsync(
            (attempt, ct) => FindOnceAsync(port, ct),
            maxAttempts,
            CheckInterval,
            cancellationToken);
        return found.Match(
            success => Succeed(port, success.Value),
            failure => FailNotFound(port, timeout));
    }

    /// <summary>
    /// One check: is the port listening, and if so, which process does the first query that answers name?
    /// </summary>
    private async Task<Result<ProcessId, string>> FindOnceAsync(Port port, CancellationToken cancellationToken)
    {
        if (!IsListening(port))
        {
            return new Result<ProcessId, string>.Failure($"Port {port} is not listening yet");
        }

        var queries = ListeningProcessQuery.Choose(_platform, port);
        var found = await FindFirstAsync(queries, cancellationToken);
        return found.Match(
            some => new Result<ProcessId, string>.Success(some.Value),
            none => FailNoProcessFound(port));
    }

    private static Result<ProcessId, string> FailNoProcessFound(Port port) =>
        new Result<ProcessId, string>.Failure($"No process found listening on port {port}");

    /// <summary>
    /// The process ID the first of <paramref name="queries"/> found: each next query is a fallback, run only when the
    /// ones before it found nothing.
    /// </summary>
    private async Task<Option<ProcessId>> FindFirstAsync(IEnumerable<ListeningProcessQuery> queries, CancellationToken cancellationToken)
    {
        var notFound = new Option<ProcessId>.None();
        return await queries
            .ToAsyncEnumerable()
            .Select(async (ListeningProcessQuery query, CancellationToken token) => await RunAsync(query, token))
            .FirstOrDefaultAsync(IsFound, notFound, cancellationToken);
    }

    private static bool IsFound(Option<ProcessId> processId) => processId.Match(some => true, none => false);

    private static bool IsListening(Port port)
    {
        var listeners = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
        return listeners.Any(listener => listener.Port == port.Value);
    }

    /// <summary>
    /// Runs <paramref name="query"/>'s command and reads the process ID it printed. <c>None</c> when it found none,
    /// or failed: it isn't installed (lsof is missing on some minimal images, and ss is the fallback), exited with an
    /// error (lsof exits with 1 when nothing listens), or timed out.
    /// </summary>
    private async Task<Option<ProcessId>> RunAsync(ListeningProcessQuery query, CancellationToken cancellationToken)
    {
        var run = await _commands.RunAsync(query.FileName, query.Arguments, QueryTimeout, cancellationToken);
        return run.Match(
            printed => query.ParseOutput(printed.Value),
            failed => IgnoreFailedQuery(failed.Error));
    }

    private Option<ProcessId> IgnoreFailedQuery(string failure)
    {
        LogQueryFoundNothing(failure);
        return new Option<ProcessId>.None();
    }

    private Result<ProcessId, string> Succeed(Port port, ProcessId processId)
    {
        LogServiceFound(port, processId);
        return new Result<ProcessId, string>.Success(processId);
    }

    private Result<ProcessId, string> FailNotFound(Port port, TimeSpan timeout)
    {
        return new Result<ProcessId, string>.Failure($"No service found on port {port} within {timeout}");
    }
}
