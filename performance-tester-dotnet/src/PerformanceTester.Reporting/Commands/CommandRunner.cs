using System.ComponentModel;
using PerformanceTester.Functional;

namespace PerformanceTester.Reporting.Commands;

/// <summary>
/// Runs a command (<c>lsblk</c>, PowerShell) and returns what it printed. Shell code, shared by the detectors.
/// </summary>
internal sealed class CommandRunner
{
    /// <summary>
    /// Runs <paramref name="fileName"/> with <paramref name="arguments"/>, waiting at most <paramref name="timeout"/>;
    /// a command still running then is stopped.
    /// </summary>
    /// <returns>
    /// Its standard output; a failure, with the reason, when it couldn't be started (not installed), timed out, or
    /// exited with an error.
    /// </returns>
    public async Task<Result<string, string>> RunAsync(string fileName, string arguments, TimeSpan timeout)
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

        using var timeLimit = new CancellationTokenSource(timeout);
        var readingOutput = process.StandardOutput.ReadToEndAsync(timeLimit.Token);
        var readingError = process.StandardError.ReadToEndAsync(timeLimit.Token);
        var exited = process.WaitForExitAsync(timeLimit.Token);
        var exiting = Task.WhenAll(readingOutput, readingError, exited);
        await exiting.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (exiting.IsCanceled)
        {
            Stop(process);
            var seconds = timeout.TotalSeconds.ToString(CultureInfo.InvariantCulture);
            return new Result<string, string>.Failure($"{fileName} timed out after {seconds}s");
        }

        // Anything other than the time limit is unexpected: let it propagate.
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
