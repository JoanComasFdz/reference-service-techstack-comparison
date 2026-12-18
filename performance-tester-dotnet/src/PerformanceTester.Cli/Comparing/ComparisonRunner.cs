using PerformanceTester.Cli.Ending;
using PerformanceTester.Cli.Screen;
using PerformanceTester.Reporting;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Cli.Comparing;

/// <summary>
/// Compares the reports in a folder and shows how it went. Shell: reads, writes through Reporting, and lets the pure
/// <see cref="CompareOutput"/> decide what to write.
/// </summary>
internal sealed class ComparisonRunner
{
    private readonly TestReportLoader _loader;
    private readonly ComparisonReportGenerator _generator;
    private readonly ConsoleScreen _screen;

    public ComparisonRunner(TestReportLoader loader, ComparisonReportGenerator generator, ConsoleScreen screen)
    {
        _loader = loader;
        _generator = generator;
        _screen = screen;
    }

    /// <summary>Compares the reports in <paramref name="folder"/>; returns how the CLI ends.</summary>
    public async Task<ExitCode> RunAsync(ResultsSourceFolder folder, CancellationToken cancellationToken)
    {
        var outcome = await CompareAsync(folder, cancellationToken);
        var ending = CompareOutput.Ending(outcome, folder);
        _screen.Print(ending.Lines);
        return ending.ExitCode;
    }

    /// <summary>
    /// Reads the reports, then writes their comparison. Cancelling throws out of the reading or the writing: caught
    /// here, once, as <see cref="CompareOutcome.Cancelled"/>.
    /// </summary>
    private async Task<CompareOutcome> CompareAsync(ResultsSourceFolder folder, CancellationToken cancellationToken)
    {
        try
        {
            var loaded = await _loader.LoadFromFolderAsync(folder, cancellationToken);
            return await loaded.Match(
                success => CompareLoadedAsync(success.Value, folder, cancellationToken),
                failure => Unreadable(failure.Error));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new CompareOutcome.Cancelled();
        }
    }

    private Task<CompareOutcome> CompareLoadedAsync(
        IReadOnlyList<TestReport> loaded,
        ResultsSourceFolder folder,
        CancellationToken cancellationToken)
    {
        var toCompare = ReportsToCompare.Parse(loaded);
        return toCompare.Match(
            success => WriteAsync(success.Value, folder, cancellationToken),
            failure => NothingToCompare());
    }

    private async Task<CompareOutcome> WriteAsync(
        ReportsToCompare reports,
        ResultsSourceFolder folder,
        CancellationToken cancellationToken)
    {
        var written = await _generator.GenerateComparisonReportAsync(folder, reports, cancellationToken);
        return written.Match<CompareOutcome>(
            path => new CompareOutcome.Saved(reports, path.Value),
            failure => new CompareOutcome.Unwritable(reports, failure.Error));
    }

    private static Task<CompareOutcome> Unreadable(string reason)
    {
        CompareOutcome unreadable = new CompareOutcome.Unreadable(reason);
        return Task.FromResult(unreadable);
    }

    private static Task<CompareOutcome> NothingToCompare()
    {
        CompareOutcome nothing = new CompareOutcome.NothingToCompare();
        return Task.FromResult(nothing);
    }
}
