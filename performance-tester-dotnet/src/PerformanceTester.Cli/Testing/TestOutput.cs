using PerformanceTester.Cli.Ending;
using PerformanceTester.Cli.Screen;
using PerformanceTester.Orchestration;

namespace PerformanceTester.Cli.Testing;

/// <summary>
/// What the test command writes, and how it ends. Pure.
/// </summary>
internal static class TestOutput
{
    /// <summary>
    /// Before the run: the settings, then the heading the run's log lines and progress line go under.
    /// </summary>
    public static IReadOnlyList<ConsoleLine> DescribeConfiguration(TestConfiguration config)
    {
        var rows = ConfigurationTable.FormatRows(config);
        var configurationHeading = ConsoleLines.FormatHeading("Performance Test Configuration");
        var runningHeading = ConsoleLines.FormatHeading("Running Performance Test");
        return [.. configurationHeading, .. rows, ConsoleLines.Blank, .. runningHeading];
    }

    /// <summary>Options or the configuration were rejected: every reason, one per line, and exit 1. Nothing ran.</summary>
    public static CommandEnding DescribeRejected(IReadOnlyList<string> reasons)
    {
        IReadOnlyList<ConsoleLine> lines = reasons.Select(ConsoleLines.FormatError).ToList();
        return new CommandEnding(lines, ExitCode.Error);
    }

    /// <summary>
    /// After the run: what it measured and where the reports are (exit 0, or exit 4 with a warning when an API test
    /// was cut short), the phase that failed (exit 3), or that the user cancelled it (exit 130).
    /// </summary>
    public static CommandEnding DescribeEnding(TestOutcome outcome, TestConfiguration config) =>
        outcome.Match(
            measured => DescribeMeasured(measured, config),
            failed => DescribeFailure(failed.Error),
            cancelled => DescribeCancelled());

    private static CommandEnding DescribeMeasured(TestOutcome.Measured measured, TestConfiguration config)
    {
        var rows = ResultsTable.FormatRows(measured.Report);
        var heading = ConsoleLines.FormatHeading("Test Results");
        // The run still completes when an API test is aborted (its reports record the abort), but its API numbers
        // are partial, so it exits with its own code.
        var limit = config.Api.MaxConsecutiveFailures;
        IReadOnlyList<ConsoleLine> readAborted = measured.Report.Results.Phase3Api.WasAborted
            ? [ConsoleLines.FormatWarning($"API test aborted after {limit} consecutive failed requests")]
            : [];
        IReadOnlyList<ConsoleLine> writeAborted = measured.Report.Results.Phase4WriteApi?.WasAborted == true
            ? [ConsoleLines.FormatWarning($"Write API test aborted after {limit} consecutive failed requests")]
            : [];
        IReadOnlyList<ConsoleLine> aborted = [.. readAborted, .. writeAborted];
        var saved = ConsoleLines.FormatSuccess($"Reports saved to: {config.ResultsFolder.Value}");
        IReadOnlyList<ConsoleLine> lines = [ConsoleLines.Blank, .. heading, .. rows, ConsoleLines.Blank, .. aborted, saved];
        var exitCode = aborted.Count == 0 ? ExitCode.Success : ExitCode.Partial;
        return new CommandEnding(lines, exitCode);
    }

    private static CommandEnding DescribeFailure(TestRunError error)
    {
        var failed = ConsoleLines.FormatError($"{error.Phase} failed: {error.Message}");
        IReadOnlyList<ConsoleLine> lines = [failed];
        return new CommandEnding(lines, ExitCode.TestFailed);
    }

    private static CommandEnding DescribeCancelled()
    {
        var cancelled = ConsoleLines.FormatWarning("Test cancelled by user");
        IReadOnlyList<ConsoleLine> lines = [cancelled];
        return new CommandEnding(lines, ExitCode.Cancelled);
    }
}
