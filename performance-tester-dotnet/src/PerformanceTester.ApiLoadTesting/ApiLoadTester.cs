using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Logging;
using PerformanceTester.ApiLoadTesting.K6;
using PerformanceTester.ApiLoadTesting.Reading;
using PerformanceTester.ApiLoadTesting.Summary;
using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Files;
using PerformanceTester.Infrastructure.Time;

namespace PerformanceTester.ApiLoadTesting;

/// <summary>
/// Loads the service's HTTP API with k6: virtual users send the request in a loop for a set duration (a read of
/// <c>/kpi</c> or a write to <c>/instrument-status</c>), and the result says how many requests were made, how many failed, how long they took and how fast they went.
/// </summary>
/// <remarks>
/// Each run finds k6, writes a script for the run, runs k6 and reads its JSON output while it runs, then summarises.
/// k6 must be installed (on the <c>PATH</c>, in <c>~/.local/bin</c> or in <c>/usr/local/bin</c>).
/// </remarks>
public sealed partial class ApiLoadTester
{
    [LoggerMessage(Level = LogLevel.Information, Message = "=== Starting API test: {Method} {Url}, duration: {Duration}, VUs: {VirtualUsers}, maxConsecutiveFailures: {FailureLimit} ===")]
    private partial void LogTestStarting(string method, TargetUrl url, LoadDuration duration, VirtualUsers virtualUsers, ConsecutiveFailureLimit failureLimit);

    [LoggerMessage(Level = LogLevel.Information, Message = "Test completed: {TotalRequests} requests, {FailedRequests} failed")]
    private partial void LogTestCompleted(RequestCount totalRequests, RequestCount failedRequests);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Test aborted: {TotalRequests} requests, {FailedRequests} failed, reason: {Reason}")]
    private partial void LogTestAborted(RequestCount totalRequests, RequestCount failedRequests, string reason);

    [LoggerMessage(Level = LogLevel.Debug, Message = "k6 found: {Path}")]
    private partial void LogK6Found(string path);

    [LoggerMessage(Level = LogLevel.Information, Message = "Generated k6 script: {Path}")]
    private partial void LogScriptWritten(string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Couldn't delete the k6 script: {Path}")]
    private partial void LogScriptNotDeleted(Exception exception, string path);

    [LoggerMessage(Level = LogLevel.Information, Message = "Starting k6: k6 run --quiet --summary-mode=disabled --out json=- {Path}")]
    private partial void LogK6Starting(string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{UnreadableLines} lines of k6's output couldn't be read: their measurements, perhaps requests, are missing from the results")]
    private partial void LogOutputUnreadable(int unreadableLines);

    [LoggerMessage(Level = LogLevel.Information, Message = "k6 exited with code {ExitCode}")]
    private partial void LogK6Exited(int exitCode);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Unreadable k6 output line: {Line}")]
    private partial void LogUnreadableLine(string line);

    [LoggerMessage(Level = LogLevel.Debug, Message = "k6: {Line}")]
    private partial void LogK6ErrorLine(string line);

    private readonly ILogger<ApiLoadTester> _logger;

    internal ApiLoadTester(ILogger<ApiLoadTester> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Where scripts go unless the caller chooses: <c>~/.cache/performance-tester/k6</c>. Not <c>/tmp</c>, which k6
    /// installed as a snap can't read.
    /// </summary>
    public static DirectoryInfo DefaultScriptDirectory { get; } = FindDefaultScriptDirectory();

    /// <summary>
    /// Runs k6 with <paramref name="request"/> for <paramref name="duration"/>, and waits until it exits.
    /// </summary>
    /// <param name="request">What to send, and to which endpoint.</param>
    /// <param name="duration">How long to send requests.</param>
    /// <param name="virtualUsers">How many virtual users send requests at the same time.</param>
    /// <param name="failureLimit">After how many failed requests in a row a virtual user aborts the test.</param>
    /// <param name="scriptDirectory">Where to write the run's k6 script, deleted after the run.</param>
    /// <param name="reportProgress">Receives what happens during the run.</param>
    /// <param name="cancellationToken">Stops k6 and the run.</param>
    /// <returns>
    /// The result, including when the test was aborted after consecutive failures; a failure when k6 couldn't be
    /// found, the script couldn't be written, or k6 failed.
    /// </returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public async Task<Result<ApiLoadTestResult, string>> RunAsync(
        LoadRequest request,
        LoadDuration duration,
        VirtualUsers virtualUsers,
        ConsecutiveFailureLimit failureLimit,
        DirectoryInfo scriptDirectory,
        Action<ApiLoadTesterProgress> reportProgress,
        CancellationToken cancellationToken = default)
    {
        LogTestStarting(request.Method, request.Target, duration, virtualUsers, failureLimit);
        var script = K6Script.Render(request, duration, virtualUsers, failureLimit);
        var k6 = await FindK6Async(cancellationToken);
        var result = await k6.BindAsync(k6Path => RunScriptAsync(k6Path, script, scriptDirectory, duration, reportProgress, cancellationToken));
        result.Tap(test => test.Outcome.Match(
            completed => LogTestCompleted(test.TotalRequests, test.FailedRequests),
            aborted => LogTestAborted(test.TotalRequests, test.FailedRequests, aborted.Reason)));
        return result;
    }

    private static DirectoryInfo FindDefaultScriptDirectory()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var path = Path.Combine(home, ".cache", "performance-tester", "k6");
        return new DirectoryInfo(path);
    }

    /// <summary>
    /// The first of k6's usual places where <c>k6 version</c> runs.
    /// </summary>
    private async Task<Result<string, string>> FindK6Async(CancellationToken cancellationToken)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var userBin = Path.Combine(home, ".local", "bin", "k6");
        string[] candidates = ["k6", userBin, "/usr/local/bin/k6"];
        var notFound = new Option<string>.None();
        var found = await candidates
            .ToAsyncEnumerable()
            .Where(async (string candidate, CancellationToken token) => await CanRunAsync(candidate, token))
            .Select(ToFound)
            .FirstOrDefaultAsync(notFound, cancellationToken);
        return found.Match(
            some => Succeed(some.Value),
            none => FailNotFound(candidates));
    }

    private static Option<string> ToFound(string k6Path) => new Option<string>.Some(k6Path);

    private Result<string, string> Succeed(string k6Path)
    {
        LogK6Found(k6Path);
        return new Result<string, string>.Success(k6Path);
    }

    private static Result<string, string> FailNotFound(IReadOnlyList<string> candidates)
    {
        var tried = string.Join(", ", candidates);
        return new Result<string, string>.Failure(
            $"k6 was not found (tried {tried}). Install it: https://grafana.com/docs/k6/latest/set-up/install-k6/");
    }

    private static async Task<bool> CanRunAsync(string k6Path, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo(k6Path, "version")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        try
        {
            using var process = Process.Start(startInfo);
            if (process is null)
            {
                return false;
            }

            await process.WaitForExitAsync(cancellationToken);
            return process.ExitCode == 0;
        }
        catch (Win32Exception)
        {
            // Not there, or not executable.
            return false;
        }
    }

    /// <summary>
    /// Writes the script, runs it, and deletes it whatever happened.
    /// </summary>
    private async Task<Result<ApiLoadTestResult, string>> RunScriptAsync(
        string k6Path,
        string script,
        DirectoryInfo scriptDirectory,
        LoadDuration duration,
        Action<ApiLoadTesterProgress> reportProgress,
        CancellationToken cancellationToken)
    {
        var scriptId = Guid.NewGuid();
        var scriptPath = Path.Combine(scriptDirectory.FullName, $"k6-script-{scriptId:N}.js");
        var scriptFile = new FileInfo(scriptPath);
        try
        {
            var written = await WriteScriptAsync(scriptFile, script, cancellationToken);
            return await written.BindAsync(file => RunK6Async(k6Path, file, duration, reportProgress, cancellationToken));
        }
        finally
        {
            DeleteScript(scriptFile);
        }
    }

    private async Task<Result<FileInfo, string>> WriteScriptAsync(FileInfo scriptFile, string script, CancellationToken cancellationToken)
    {
        try
        {
            scriptFile.Directory?.Create();
            await File.WriteAllTextAsync(scriptFile.FullName, script, cancellationToken);
            LogScriptWritten(scriptFile.FullName);
            return new Result<FileInfo, string>.Success(scriptFile);
        }
        catch (Exception ex) when (FileErrors.IsExpected(ex))
        {
            return new Result<FileInfo, string>.Failure($"Couldn't write the k6 script to {scriptFile.FullName}: {ex.Message}");
        }
    }

    private void DeleteScript(FileInfo scriptFile)
    {
        try
        {
            scriptFile.Delete();
        }
        catch (Exception ex) when (FileErrors.IsExpected(ex))
        {
            LogScriptNotDeleted(ex, scriptFile.FullName);
        }
    }

    /// <summary>
    /// Runs k6 and reads its output line by line while it runs; each line <see cref="K6OutputLines"/> keeps goes through
    /// <see cref="OutputReader.Decide"/>.
    /// Cancelling kills k6, which ends its output; then <see cref="OperationCanceledException"/> is thrown. k6 is
    /// killed too if anything else ends the run early.
    /// </summary>
    private async Task<Result<ApiLoadTestResult, string>> RunK6Async(
        string k6Path,
        FileInfo scriptFile,
        LoadDuration duration,
        Action<ApiLoadTesterProgress> reportProgress,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo(k6Path)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("run");
        // The data shares stdout with k6's own console output: its banner, its end-of-test summary and its progress
        // line, rewritten once a second, which cut JSON lines in two and lost a few points every run (a request among
        // them). Quiet and without a summary, k6 writes only the data there.
        startInfo.ArgumentList.Add("--quiet");
        startInfo.ArgumentList.Add("--summary-mode=disabled");
        startInfo.ArgumentList.Add("--out");
        startInfo.ArgumentList.Add("json=-");
        startInfo.ArgumentList.Add(scriptFile.FullName);
        // k6 reports its usage to Grafana by default: a benchmark run sends nothing anywhere but the service.
        startInfo.Environment["K6_NO_USAGE_REPORT"] = "true";
        using var process = new Process { StartInfo = startInfo };
        LogK6Starting(scriptFile.FullName);
        process.Start();
        var startedAt = RunClock.UtcNow;
        try
        {
            using var killOnCancel = cancellationToken.Register(() => Kill(process));
            var started = new ApiLoadTesterProgress.TestStarted(duration);
            reportProgress(started);
            var errorOutput = ReadErrorOutputAsync(process.StandardError);
            var points = new List<K6Point>();
            var state = ReadingState.StartAt(startedAt, duration);
            await foreach (var line in K6OutputLines.ReadAsync(process.StandardOutput.BaseStream))
            {
                var now = RunClock.UtcNow;
                var step = OutputReader.Decide(state, line, now);
                state = step.Next;
                CarryOut(step.Actions, points, reportProgress);
            }

            await process.WaitForExitAsync(CancellationToken.None);
            if (state.Unreadable.Value > 0)
            {
                LogOutputUnreadable(state.Unreadable.Value);
            }

            var endedAt = RunClock.UtcNow;
            var errorText = await errorOutput;
            cancellationToken.ThrowIfCancellationRequested();
            LogK6Exited(process.ExitCode);
            var finished = new ApiLoadTesterProgress.TestFinished(state.Requests, state.Failed);
            reportProgress(finished);
            var outcome = K6Exit.Interpret(process.ExitCode, errorText);
            var testDuration = endedAt - startedAt;
            return outcome.Select(ended => LoadTestSummary.Summarize(points, startedAt, testDuration, ended) with { UnreadableLines = state.Unreadable });
        }
        finally
        {
            // Whatever ended the run, k6 doesn't outlive it: it would keep loading the service.
            Kill(process);
        }
    }

    private void CarryOut(IReadOnlyList<ReadingAction> actions, List<K6Point> points, Action<ApiLoadTesterProgress> reportProgress)
    {
        foreach (var action in actions)
        {
            action.Match(
                keepPoint => points.Add(keepPoint.Point),
                report => reportProgress(report.Progress),
                logUnreadable => LogUnreadableLine(logUnreadable.Line));
        }
    }

    /// <summary>
    /// k6's error output, logged line by line at debug level: it holds a warning for every failed request.
    /// </summary>
    private async Task<string> ReadErrorOutputAsync(StreamReader errorOutput)
    {
        var text = new StringBuilder();
        while (await errorOutput.ReadLineAsync() is { } line)
        {
            LogK6ErrorLine(line);
            text.AppendLine(line);
        }

        return text.ToString();
    }

    private static void Kill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // k6 had already exited.
        }
    }

}
