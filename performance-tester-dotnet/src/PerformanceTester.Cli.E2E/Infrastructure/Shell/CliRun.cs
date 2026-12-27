using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Xunit.Abstractions;

namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

/// <summary>One run of the CLI: the process, and every line it writes, in order, as the terminal shows them.</summary>
internal sealed partial class CliRun : IAsyncDisposable
{
    private static readonly TimeSpan s_longestRun = TimeSpan.FromMinutes(5);

    private readonly Process _process;
    private readonly List<string> _lines = [];
    private readonly ITestOutputHelper _output;
    private readonly List<(string Start, TaskCompletionSource Shown)> _awaitedLines = [];

    private CliRun(Process process, ITestOutputHelper output)
    {
        _process = process;
        _output = output;
    }

    public static CliRun Start(
        string dotnet,
        string cliPath,
        IEnumerable<string> arguments,
        string currentFolder,
        IReadOnlyDictionary<string, string> environment,
        ITestOutputHelper output)
    {
        var startInfo = new ProcessStartInfo(dotnet)
        {
            WorkingDirectory = currentFolder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        startInfo.ArgumentList.Add(cliPath);
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        foreach (var (name, value) in environment)
        {
            startInfo.Environment[name] = value;
        }

        var typed = startInfo.ArgumentList.Skip(1);
        output.WriteLine($"$ performance-tester {string.Join(' ', typed)}");

        var process = new Process { StartInfo = startInfo };
        var run = new CliRun(process, output);
        process.OutputDataReceived += (_, e) => run.Add(e.Data);
        process.ErrorDataReceived += (_, e) => run.Add(e.Data);
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return run;
    }

    /// <summary>
    /// Whether the CLI exited and every line it wrote has been read in. An exit alone isn't enough: the last lines can
    /// still be on their way, until <see cref="WaitUntilFinishedAsync"/> drains them.
    /// </summary>
    public bool HasFinished { get; private set; }

    public async Task WaitUntilFinishedAsync()
    {
        using var timeout = new CancellationTokenSource(s_longestRun);
        await _process.WaitForExitAsync(timeout.Token);
        // The exit can come before the last lines are read: WaitForExit() drains them.
        _process.WaitForExit();
        HasFinished = true;
        _output.WriteLine($"[exit {_process.ExitCode}]");
    }

    /// <summary>
    /// Waits until the CLI has shown a line that starts with <paramref name="start"/>; fails if it exits without
    /// showing one.
    /// </summary>
    public async Task WaitUntilShownAsync(string start)
    {
        var shown = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_lines)
        {
            if (_lines.Any(shownLine => StartsWith(shownLine, start)))
            {
                return;
            }

            _awaitedLines.Add((start, shown));
        }

        using var timeout = new CancellationTokenSource(s_longestRun);
        var exited = _process.WaitForExitAsync(timeout.Token);
        var first = await Task.WhenAny(shown.Task, exited);
        if (first != shown.Task)
        {
            throw new InvalidOperationException($"The CLI ended without showing a line starting with \"{start}\".");
        }
    }

    /// <summary>
    /// What Ctrl+C does in a terminal: SIGINT to the CLI. <c>dotnet performance-tester.dll</c> runs the CLI in the
    /// <c>dotnet</c> process itself, so the signal reaches it.
    /// </summary>
    public void Interrupt()
    {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsMacOS())
        {
            throw new PlatformNotSupportedException("Ctrl+C is sent as SIGINT, which only Linux and macOS have.");
        }

        var result = SendSignal(_process.Id, SigInt);
        if (result != 0)
        {
            throw new InvalidOperationException($"SIGINT couldn't be sent to the CLI (errno {Marshal.GetLastPInvokeError()}).");
        }
    }

    public int ExitCode => _process.ExitCode;

    /// <summary>The lines the terminal shows, without the cursor movements that redraw the progress line.</summary>
    public IReadOnlyList<string> Lines
    {
        get
        {
            lock (_lines)
            {
                return [.. _lines];
            }
        }
    }

    private void Add(string? line)
    {
        if (line is null)
        {
            return;
        }

        var shown = AnsiEscape().Replace(line, string.Empty);
        lock (_lines)
        {
            _lines.Add(shown);
            var awaited = _awaitedLines.Where(awaitedLine => StartsWith(shown, awaitedLine.Start)).ToList();
            foreach (var awaitedLine in awaited)
            {
                awaitedLine.Shown.TrySetResult();
                _awaitedLines.Remove(awaitedLine);
            }
        }

        _output.WriteLine(shown);
    }

    public async ValueTask DisposeAsync()
    {
        if (!_process.HasExited)
        {
            _process.Kill(entireProcessTree: true);
            await _process.WaitForExitAsync();
        }

        _process.Dispose();
    }

    private static bool StartsWith(string line, string start) =>
        line.TrimStart().StartsWith(start, StringComparison.Ordinal);

    private const int SigInt = 2;

    [DllImport("libc", EntryPoint = "kill", SetLastError = true)]
    private static extern int SendSignal(int pid, int signal);

    [GeneratedRegex(@"\x1b\[[0-9;]*[A-Za-z]")]
    private static partial Regex AnsiEscape();
}
