using System.Globalization;
using PerformanceTester.Cli.Ending;
using PerformanceTester.Cli.Screen;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Cli.Comparing;

/// <summary>
/// What the compare command writes, and how it ends. Pure.
/// </summary>
internal static class CompareOutput
{
    /// <summary>The folder was rejected (empty): why, and exit 1. Nothing ran.</summary>
    public static CommandEnding DescribeRejected(string reason)
    {
        var error = ConsoleLines.FormatError(reason);
        IReadOnlyList<ConsoleLine> lines = [error];
        return new CommandEnding(lines, ExitCode.Error);
    }

    /// <summary>
    /// After the comparison: how many reports it read and where it wrote (exit 0), that the folder isn't there, why it
    /// couldn't read or write (exit 1), that there was nothing to compare (exit 1), or that the user cancelled it
    /// (exit 130).
    /// </summary>
    public static CommandEnding DescribeEnding(CompareOutcome outcome, ResultsSourceFolder folder) =>
        outcome.Match(
            saved => DescribeSaved(saved),
            unwritable => DescribeUnwritable(unwritable),
            nothingToCompare => DescribeNothingToCompare(folder),
            folderNotFound => DescribeError($"Results folder not found: {folder}"),
            unreadable => DescribeError($"Error reading the reports: {unreadable.Reason}"),
            cancelled => DescribeCancelled());

    private static CommandEnding DescribeSaved(CompareOutcome.Saved saved)
    {
        var loaded = DescribeLoaded(saved.Reports);
        var success = ConsoleLines.FormatSuccess($"Comparison report saved to: {saved.Path}");
        IReadOnlyList<ConsoleLine> lines = [loaded, success];
        return new CommandEnding(lines, ExitCode.Success);
    }

    private static CommandEnding DescribeUnwritable(CompareOutcome.Unwritable unwritable)
    {
        var loaded = DescribeLoaded(unwritable.Reports);
        var error = ConsoleLines.FormatError($"Error writing the comparison: {unwritable.Reason}");
        IReadOnlyList<ConsoleLine> lines = [loaded, error];
        return new CommandEnding(lines, ExitCode.Error);
    }

    private static CommandEnding DescribeNothingToCompare(ResultsSourceFolder folder)
    {
        var warning = ConsoleLines.FormatWarning($"No test report files found in: {folder.Value}");
        var hint = ConsoleLines.FormatPlain("Run 'performance-tester test' first to generate reports.");
        IReadOnlyList<ConsoleLine> lines = [warning, hint];
        return new CommandEnding(lines, ExitCode.Error);
    }

    private static CommandEnding DescribeError(string message)
    {
        var error = ConsoleLines.FormatError(message);
        IReadOnlyList<ConsoleLine> lines = [error];
        return new CommandEnding(lines, ExitCode.Error);
    }

    private static CommandEnding DescribeCancelled()
    {
        var cancelled = ConsoleLines.FormatWarning("Operation cancelled by user");
        IReadOnlyList<ConsoleLine> lines = [cancelled];
        return new CommandEnding(lines, ExitCode.Cancelled);
    }

    private static ConsoleLine DescribeLoaded(ReportsToCompare reports)
    {
        var count = reports.Value.Count.ToString(CultureInfo.InvariantCulture);
        return ConsoleLines.FormatInfo($"Loaded {count} test report(s)");
    }
}
