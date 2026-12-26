using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;

namespace PerformanceTester.SystemMonitoring.Reading;

/// <summary>
/// One long-lived PowerShell process running a script that answers each line written to it with one line. Asking it
/// costs a query, not a process start: starting PowerShell every sample cost the host CPU the run measures.
/// </summary>
/// <remarks>
/// Shell code. The process starts on the first question, with the path that question gives, and ends when the session
/// is disposed: its input is closed, which ends the script's loop, and it is killed if it is still running a moment
/// later. After a failure (it couldn't start, exited, or didn't answer in time) the process is stopped, and the next
/// question starts a new one.
/// </remarks>
internal sealed partial class PowerShellSession(string script, ILogger logger) : IAsyncDisposable
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Started PowerShell at {Path} (process {ProcessId}) to query the Windows host")]
    private partial void LogPowerShellStarted(string path, int processId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "PowerShell exited before it could be stopped")]
    private partial void LogPowerShellAlreadyExited(Exception exception);

    private static readonly TimeSpan ExitGrace = TimeSpan.FromSeconds(2);

    private readonly StringBuilder _errors = new();
    private Option<Process> _process = new Option<Process>.None();

    /// <summary>
    /// Asks the script for its next answer, starting PowerShell at <paramref name="powerShellPath"/> first if it isn't
    /// running. Waits at most <paramref name="timeout"/>.
    /// </summary>
    /// <returns>The line the script printed, or a failure when PowerShell couldn't start, exited, or didn't answer in time.</returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public async Task<Result<string, string>> AskAsync(
        string powerShellPath,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var running = _process.Match(
            some => new Result<Process, string>.Success(some.Value),
            none => Start(powerShellPath));
        return await running.Match(
            started => AskRunningAsync(started.Value, timeout, cancellationToken),
            failed => FailAsync(failed.Error));
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync() => await StopAsync();

    private Result<Process, string> Start(string powerShellPath)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = powerShellPath,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        // -EncodedCommand takes the script as Base64 of UTF-16LE, so no quoting survives the trip through WSL.
        var utf16 = Encoding.Unicode.GetBytes(script);
        var encoded = Convert.ToBase64String(utf16);
        foreach (var argument in (string[])["-NoLogo", "-NoProfile", "-NonInteractive", "-EncodedCommand", encoded])
        {
            startInfo.ArgumentList.Add(argument);
        }

        var process = new Process { StartInfo = startInfo };
        process.ErrorDataReceived += (_, line) => KeepError(line.Data);
        try
        {
            process.Start();
        }
        catch (Win32Exception ex)
        {
            process.Dispose();
            return new Result<Process, string>.Failure($"PowerShell couldn't be started at {powerShellPath}: {ex.Message}");
        }

        process.BeginErrorReadLine();
        _process = new Option<Process>.Some(process);
        LogPowerShellStarted(powerShellPath, process.Id);
        return new Result<Process, string>.Success(process);
    }

    private async Task<Result<string, string>> AskRunningAsync(Process process, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var timeLimit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeLimit.CancelAfter(timeout);
        var answering = AnswerAsync(process, timeLimit.Token);
        await ((Task)answering).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (answering.IsCanceled)
        {
            // A late answer would be read as the next one: stop this process; the next question starts another.
            await StopAsync();
            cancellationToken.ThrowIfCancellationRequested();
            var message = string.Create(CultureInfo.InvariantCulture, $"PowerShell didn't answer within {timeout.TotalSeconds}s");
            return new Result<string, string>.Failure(message);
        }

        // Anything other than cancellation is unexpected: let it propagate.
        var answer = await answering;
        return await answer.Match(
            line => SucceedAsync(line.Value),
            exited => FailExitedAsync());
    }

    /// <summary>The script's next line; none when PowerShell has exited.</summary>
    private static async Task<Option<string>> AnswerAsync(Process process, CancellationToken cancellationToken)
    {
        try
        {
            var question = ReadOnlyMemory<char>.Empty;
            await process.StandardInput.WriteLineAsync(question, cancellationToken);
            await process.StandardInput.FlushAsync(cancellationToken);
        }
        catch (IOException)
        {
            // The pipe is closed: PowerShell has exited.
            return new Option<string>.None();
        }

        var line = await process.StandardOutput.ReadLineAsync(cancellationToken);
        return line is { } text ? new Option<string>.Some(text) : new Option<string>.None();
    }

    private static Task<Result<string, string>> SucceedAsync(string line)
    {
        var answered = new Result<string, string>.Success(line);
        return Task.FromResult<Result<string, string>>(answered);
    }

    private static Task<Result<string, string>> FailAsync(string reason)
    {
        var failed = new Result<string, string>.Failure(reason);
        return Task.FromResult<Result<string, string>>(failed);
    }

    private async Task<Result<string, string>> FailExitedAsync()
    {
        await StopAsync();
        var errors = ReadErrors();
        return new Result<string, string>.Failure($"PowerShell exited: {errors}");
    }

    private void KeepError(string? line)
    {
        if (line is null)
        {
            return;
        }

        lock (_errors)
        {
            // Only the last few lines matter, and a looping script mustn't grow this forever.
            if (_errors.Length > 4000)
            {
                _errors.Clear();
            }

            _errors.AppendLine(line);
        }
    }

    private string ReadErrors()
    {
        lock (_errors)
        {
            var text = _errors.ToString().Trim();
            return text.Length == 0 ? "no error output" : text;
        }
    }

    private async Task StopAsync()
    {
        var running = _process;
        _process = new Option<Process>.None();
        await running.Match(
            some => StopAsync(some.Value),
            none => Task.CompletedTask);
    }

    private async Task StopAsync(Process process)
    {
        using (process)
        {
            try
            {
                // End of input ends the script's loop: the clean way out, also for powershell.exe run from WSL2.
                process.StandardInput.Close();
            }
            catch (IOException)
            {
                // Already exited.
            }

            using var grace = new CancellationTokenSource(ExitGrace);
            var exiting = process.WaitForExitAsync(grace.Token);
            await exiting.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            if (exiting.IsCompletedSuccessfully)
            {
                return;
            }

            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException ex)
            {
                // It exited between the wait and the kill: nothing left to stop.
                LogPowerShellAlreadyExited(ex);
            }
        }
    }
}
