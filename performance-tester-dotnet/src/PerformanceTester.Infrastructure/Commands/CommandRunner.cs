using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.Commands;

/// <summary>
/// Runs a short command (<c>lsof</c>, <c>lsblk</c>, a PowerShell query) and returns what it printed. The one place
/// that starts a command, waits for it with a time limit and stops it when the limit passes. Long-lived processes (k6,
/// the PowerShell sampling session) are run by their own slices.
/// </summary>
public sealed class CommandRunner
{
    /// <summary>
    /// Runs <paramref name="fileName"/> with <paramref name="arguments"/>, waiting at most <paramref name="timeout"/>;
    /// a command still running then is stopped, with its child processes.
    /// </summary>
    /// <returns>
    /// Its standard output; a failure, with the reason, when it couldn't be started (not installed), timed out, or
    /// exited with an error.
    /// </returns>
    /// <exception cref="OperationCanceledException">
    /// When <paramref name="cancellationToken"/> is cancelled; the command is stopped first.
    /// </exception>
    public async Task<Result<string, string>> RunAsync(
        string fileName,
        string arguments,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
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
            return new Result<string, string>.Failure($"{fileName} couldn't be started: {ex.Message}");
        }

        using var timeLimit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeLimit.CancelAfter(timeout);
        // Read both streams, so a command that writes a lot to standard error can't block on a full pipe.
        var readingOutput = process.StandardOutput.ReadToEndAsync(timeLimit.Token);
        var readingError = process.StandardError.ReadToEndAsync(timeLimit.Token);
        var exited = process.WaitForExitAsync(timeLimit.Token);
        var exiting = Task.WhenAll(readingOutput, readingError, exited);
        await exiting.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (exiting.IsCanceled)
        {
            Stop(process);
            cancellationToken.ThrowIfCancellationRequested();
            var seconds = timeout.TotalSeconds.ToString(CultureInfo.InvariantCulture);
            return new Result<string, string>.Failure($"{fileName} timed out after {seconds}s");
        }

        // Anything other than the time limit or the caller's cancellation is unexpected: let it propagate.
        await exiting;
        return process.ExitCode == 0
            ? new Result<string, string>.Success(readingOutput.Result)
            : new Result<string, string>.Failure($"{fileName} exited with {process.ExitCode}: {readingError.Result.Trim()}");
    }

    private static void Stop(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // It exited between the time limit and the kill: nothing left to stop.
        }
    }
}
