using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Logging;
using PerformanceTester.Infrastructure.Commands;
using PerformanceTester.Setup.Launching;

namespace PerformanceTester.Setup;

/// <summary>
/// The service a <see cref="ServiceLauncher"/> started, running until it is stopped. Stopping asks it and the processes
/// it started to end (<c>SIGTERM</c>, which <c>docker run</c> passes on to its container), kills it when it hasn't ended
/// 10 seconds later, and then kills whichever of those processes is still running.
/// </summary>
public sealed partial class RunningService : IAsyncDisposable
{
    [LoggerMessage(Level = LogLevel.Information, Message = "The service stopped with exit code {ExitCode}")]
    private partial void LogServiceStopped(int exitCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The service didn't stop within {TimeoutSeconds}s of being asked to, so it was killed")]
    private partial void LogServiceKilled(double timeoutSeconds);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The service exited with code {ExitCode} before it was stopped")]
    private partial void LogServiceExitedEarly(int exitCode);

    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan SignalTimeout = TimeSpan.FromSeconds(5);

    private readonly Process _process;
    private readonly ServiceOutput _output;
    private readonly CommandRunner _commands;
    private readonly ILogger<RunningService> _logger;
    private bool _stopped;

    internal RunningService(Process process, ServiceOutput output, CommandRunner commands, ILogger<RunningService> logger)
    {
        _process = process;
        _output = output;
        _commands = commands;
        _logger = logger;
    }

    /// <summary>
    /// Stops the service, then closes its log file. A second call does nothing. Never fails: a service that already
    /// exited is logged, as a warning, and one that won't end is killed.
    /// </summary>
    public async Task StopAsync()
    {
        if (_stopped)
        {
            return;
        }

        _stopped = true;
        if (_process.HasExited)
        {
            LogServiceExitedEarly(_process.ExitCode);
        }
        else
        {
            await EndAsync();
        }

        _process.Dispose();
        await _output.DisposeAsync();
    }

    /// <inheritdoc cref="StopAsync"/>
    public async ValueTask DisposeAsync() => await StopAsync();

    private async Task EndAsync()
    {
        _output.Note("Stopping the service");
        var descendants = ProcessTree.FindDescendants(_process.Id);
        await AskToEndAsync(descendants);
        using var grace = new CancellationTokenSource(StopTimeout);
        var exiting = ProcessExit.WaitAsync(_process, grace.Token);
        await exiting.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (exiting.IsCanceled)
        {
            LogServiceKilled(StopTimeout.TotalSeconds);
            Kill();
            await ProcessExit.WaitAsync(_process, CancellationToken.None);
        }

        await KillLeftBehindAsync(descendants);
        LogServiceStopped(_process.ExitCode);
    }

    /// <summary>
    /// <c>SIGTERM</c> to the service and the processes it started, where there is one, so they can close their
    /// connections; Windows has no such signal, so the service and its children are killed there.
    /// </summary>
    private async Task AskToEndAsync(IReadOnlyList<int> descendants)
    {
        if (OperatingSystem.IsWindows())
        {
            Kill();
            return;
        }

        var all = descendants.Prepend(_process.Id);
        var processIds = ToArguments(all);
        // A failure means some already exited: the wait that follows returns at once for the service.
        await _commands.RunAsync("kill", $"-TERM {processIds}", SignalTimeout, CancellationToken.None);
    }

    /// <summary>Kills the processes the service started that are still running now that it has stopped.</summary>
    private async Task KillLeftBehindAsync(IReadOnlyList<int> descendants)
    {
        if (OperatingSystem.IsWindows() || descendants.Count == 0)
        {
            return;
        }

        var processIds = ToArguments(descendants);
        // A failure means they had all ended.
        await _commands.RunAsync("kill", $"-KILL {processIds}", SignalTimeout, CancellationToken.None);
    }

    private static string ToArguments(IEnumerable<int> processIds)
    {
        var ids = processIds.Select(id => id.ToString(CultureInfo.InvariantCulture));
        return string.Join(' ', ids);
    }

    private void Kill()
    {
        try
        {
            _process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // It exited between the check and the kill: nothing left to stop.
        }
    }
}
