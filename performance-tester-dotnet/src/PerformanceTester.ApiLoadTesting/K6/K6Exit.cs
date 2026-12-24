using System.Text.RegularExpressions;
using PerformanceTester.Functional;
using static PerformanceTester.Functional.Result<PerformanceTester.ApiLoadTesting.ApiLoadTestOutcome, string>;

namespace PerformanceTester.ApiLoadTesting.K6;

/// <summary>
/// What k6's exit code says about the run: <c>0</c> ran for the whole duration, <c>108</c> was aborted by the script
/// (the reason is in k6's error output), anything else failed.
/// </summary>
internal static partial class K6Exit
{
    /// <summary>k6's exit code when the script calls <c>exec.test.abort</c>.</summary>
    public const int AbortedExitCode = 108;

    private const int ErrorLinesShown = 20;

    /// <summary>
    /// The run's outcome, or a failure with the exit code and the end of k6's error output.
    /// </summary>
    public static Result<ApiLoadTestOutcome, string> Interpret(int exitCode, string errorOutput) => exitCode switch
    {
        0 => Complete(),
        AbortedExitCode => Abort(errorOutput),
        _ => DescribeFailure(exitCode, errorOutput),
    };

    /// <summary>
    /// Why the script aborted, from k6's <c>test aborted: …</c> line or the script's own <c>Aborting: …</c> message,
    /// without the script location k6 adds (<c>at default (file:///…)</c>) and the log line's closing quote.
    /// </summary>
    public static string AbortReason(string errorOutput)
    {
        var testAborted = TestAbortedLine().Match(errorOutput);
        if (testAborted.Success)
        {
            return testAborted.Groups[1].Value.Trim();
        }

        var aborting = AbortingMessage().Match(errorOutput);
        return aborting.Success ? aborting.Groups[1].Value.Trim() : "Test aborted (reason not found in output)";
    }

    private static Result<ApiLoadTestOutcome, string> Complete()
    {
        var completed = new ApiLoadTestOutcome.Completed();
        return new Success(completed);
    }

    private static Result<ApiLoadTestOutcome, string> Abort(string errorOutput)
    {
        var reason = AbortReason(errorOutput);
        var aborted = new ApiLoadTestOutcome.Aborted(reason);
        return new Success(aborted);
    }

    private static Result<ApiLoadTestOutcome, string> DescribeFailure(int exitCode, string errorOutput)
    {
        var lines = errorOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var lastLines = lines.TakeLast(ErrorLinesShown);
        var shown = string.Join(Environment.NewLine, lastLines);
        return new Failure($"k6 exited with code {exitCode}. Its error output ends with:{Environment.NewLine}{shown}");
    }

    [GeneratedRegex(@"test aborted:\s*(.+?)(?:\s+at\s+\S+\s+\(.*\))?""?\r?$", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex TestAbortedLine();

    [GeneratedRegex(@"(Aborting:.+?)(?:\s+at\s+\S+\s+\(.*\))?""?\r?$", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex AbortingMessage();
}
