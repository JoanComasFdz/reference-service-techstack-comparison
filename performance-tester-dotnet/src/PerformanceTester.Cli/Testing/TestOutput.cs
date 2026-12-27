using System.Globalization;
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
        IReadOnlyList<ConsoleLine> warnings = measured.Warnings.Select(FormatWarning).ToList();
        var saved = ConsoleLines.FormatSuccess($"Reports saved to: {config.ResultsFolder.Value}");
        IReadOnlyList<ConsoleLine> lines =
            [ConsoleLines.Blank, .. heading, .. rows, ConsoleLines.Blank, .. warnings, .. aborted, saved];
        var exitCode = aborted.Count == 0 ? ExitCode.Success : ExitCode.Partial;
        return new CommandEnding(lines, exitCode);
    }

    /// <summary>One <c>[WARN]</c> line for <paramref name="warning"/>, in the invariant culture.</summary>
    private static ConsoleLine FormatWarning(RunWarning warning)
    {
        var text = warning.Match(
            FormatCoarseCpuTime,
            notStored => string.Create(
                CultureInfo.InvariantCulture,
                $"The service stored {notStored.Rows:N0} rows for {notStored.EventCount:N0} events: the comparison won't rank this run"),
            unreadable => string.Create(
                CultureInfo.InvariantCulture,
                $"{unreadable.Test}: {unreadable.Lines:N0} lines of k6's output couldn't be read, so their measurements are missing from the results"),
            incomplete => $"The {incomplete.Monitor} monitor stopped: {incomplete.Reason}; its figures cover only part of the run");
        return ConsoleLines.FormatWarning(text);
    }

    /// <summary>
    /// The coarse CPU time's line. A CPU time of no step has no share it can be off by (two steps of nothing is
    /// infinite), so its line says that no CPU per unit can be given.
    /// </summary>
    private static string FormatCoarseCpuTime(RunWarning.CpuTimeCoarse coarse)
    {
        var invariant = CultureInfo.InvariantCulture;
        if (coarse.Steps == 0)
        {
            return string.Create(
                invariant,
                $"{coarse.Test}: the service's CPU time is only 0 steps of the {coarse.StepMilliseconds} ms CPU clock, too little to give its CPU per unit; run more events or a longer API test for finer CPU figures");
        }

        var steps = coarse.Steps.ToString("F0", invariant);
        var unit = steps == "1" ? "step" : "steps";
        return string.Create(
            invariant,
            $"{coarse.Test}: the service's CPU time is only {steps} {unit} of the {coarse.StepMilliseconds} ms CPU clock, so its CPU per unit can be off by up to {coarse.ErrorPercent:F1} %; run more events or a longer API test for finer CPU figures");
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
