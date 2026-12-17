using System.ComponentModel;
using System.Diagnostics;
using System.Net.NetworkInformation;
using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Polling;
using PerformanceTester.Infrastructure.ProcessFinding;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Infrastructure;

/// <summary>
/// Finds the process of the service under test: the one listening on its port.
/// </summary>
public sealed class ServiceDiscovery
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);

    private readonly SupportedPlatform _platform;
    private readonly ILogger<ServiceDiscovery> _logger;

    internal ServiceDiscovery(SupportedPlatform platform, ILogger<ServiceDiscovery> logger)
    {
        _platform = platform;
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
        _logger.LogInformation("Searching for service on port {Port} (timeout: {Timeout}s)", port, timeout.TotalSeconds);
        var maxAttempts = Retry.AttemptsWithin(timeout, CheckInterval);
        var found = await Retry.UntilSuccessAsync(
            (attempt, ct) => FindOnceAsync(port, ct),
            maxAttempts,
            CheckInterval,
            cancellationToken);
        return found.Match(
            success => Found(port, success.Value),
            failure => NotFound(port, timeout));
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

        var queries = ListeningProcessQuery.For(_platform, port);
        foreach (var query in queries)
        {
            var output = await RunAsync(query, cancellationToken);
            var processId = from printed in output
                            from id in query.ParseOutput(printed)
                            select id;
            // The next query is a fallback: run it only when this one found nothing.
            if (processId is Option<ProcessId>.Some some)
            {
                return new Result<ProcessId, string>.Success(some.Value);
            }
        }

        return new Result<ProcessId, string>.Failure($"No process found listening on port {port}");
    }

    private static bool IsListening(Port port)
    {
        var listeners = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
        return listeners.Any(listener => listener.Port == port.Value);
    }

    /// <summary>
    /// Runs <paramref name="query"/>'s command. <c>None</c> when the command isn't installed.
    /// </summary>
    private async Task<Option<CommandOutput>> RunAsync(ListeningProcessQuery query, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = query.FileName,
            Arguments = query.Arguments,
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
            // The program isn't installed: lsof is missing on some minimal images, and ss is the fallback.
            _logger.LogDebug(ex, "{Command} is not available", query.FileName);
            return new Option<CommandOutput>.None();
        }

        // Read both streams, so a command that writes a lot to standard error can't block on a full pipe.
        var readingOutput = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var readingError = process.StandardError.ReadToEndAsync(cancellationToken);
        await Task.WhenAll(readingOutput, readingError);
        await process.WaitForExitAsync(cancellationToken);
        var printed = new CommandOutput(process.ExitCode, readingOutput.Result);
        return new Option<CommandOutput>.Some(printed);
    }

    private Result<ProcessId, string> Found(Port port, ProcessId processId)
    {
        _logger.LogInformation("Found service on port {Port}: PID {ProcessId}", port, processId);
        return new Result<ProcessId, string>.Success(processId);
    }

    private Result<ProcessId, string> NotFound(Port port, TimeSpan timeout)
    {
        _logger.LogWarning("Service not found on port {Port} after {Timeout}s", port, timeout.TotalSeconds);
        return new Result<ProcessId, string>.Failure($"No service found on port {port} within {timeout}");
    }
}
