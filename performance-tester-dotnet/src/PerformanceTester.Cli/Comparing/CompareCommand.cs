using System.CommandLine;
using PerformanceTester.Cli.Ending;
using PerformanceTester.Cli.Screen;
using PerformanceTester.Infrastructure.Text;
using PerformanceTester.Reporting;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Cli.Comparing;

/// <summary>
/// The <c>compare</c> command: writes one comparison of every test report in a results folder.
/// </summary>
/// <remarks>
/// Shell: gathers the folder, parses it (it must not be empty; whether it exists shows when it is read), then either shows why it was rejected or reads the reports and
/// writes their comparison through Reporting's static <see cref="TestReportLoader"/> and
/// <see cref="ComparisonReportGenerator"/>, letting the pure <see cref="CompareOutput"/> decide what to show. It needs no
/// host: comparing has no service to resolve and never touches RabbitMQ or PostgreSQL.
/// </remarks>
internal sealed class CompareCommand : Command
{
    private readonly Option<string> _folder = new("--folder", "-f")
    {
        DefaultValueFactory = _ => "./test-results",
        Description = "Folder containing test result JSON files"
    };

    private readonly ConsoleScreen _screen;

    public CompareCommand(ConsoleScreen screen)
        : base("compare", "Generate comparison report from test results")
    {
        _screen = screen;
        Options.Add(_folder);
        SetAction(RunAsync);
    }

    private async Task<int> RunAsync(ParseResult parseResult, CancellationToken cancellationToken)
    {
        // The option has a default, so it always has a value; it comes from outside, so it is cleaned where it enters.
        var typed = parseResult.GetValue(_folder)!;
        var cleaned = ControlCharacters.Clean(typed);
        var folder = ResultsSourceFolder.Parse(cleaned);
        var exitCode = await folder.Match(
            success => CompareAsync(success.Value, cancellationToken),
            failure => ShowRejectedAsync(failure.Error));
        return (int)exitCode;
    }

    /// <summary>Compares the reports in <paramref name="folder"/>; returns how the CLI ends.</summary>
    private async Task<ExitCode> CompareAsync(ResultsSourceFolder folder, CancellationToken cancellationToken)
    {
        var outcome = await ReadAndWriteAsync(folder, cancellationToken);
        var ending = CompareOutput.DescribeEnding(outcome, folder);
        _screen.Print(ending.Lines);
        return ending.ExitCode;
    }

    /// <summary>
    /// Reads the reports, then writes their comparison. Cancelling throws out of the reading or the writing: caught
    /// here, once, as <see cref="CompareOutcome.Cancelled"/>.
    /// </summary>
    private static async Task<CompareOutcome> ReadAndWriteAsync(ResultsSourceFolder folder, CancellationToken cancellationToken)
    {
        try
        {
            var loaded = await TestReportLoader.LoadFromFolderAsync(folder, cancellationToken);
            return await loaded.Match(
                success => CompareLoadedAsync(success.Value, folder, cancellationToken),
                failure => FailLoading(failure.Error));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new CompareOutcome.Cancelled();
        }
    }

    private static Task<CompareOutcome> CompareLoadedAsync(
        IReadOnlyList<TestReport> loaded,
        ResultsSourceFolder folder,
        CancellationToken cancellationToken)
    {
        var toCompare = ReportsToCompare.Parse(loaded);
        return toCompare.Match(
            success => WriteAsync(success.Value, folder, cancellationToken),
            failure => FailNothingToCompare());
    }

    private static async Task<CompareOutcome> WriteAsync(
        ReportsToCompare reports,
        ResultsSourceFolder folder,
        CancellationToken cancellationToken)
    {
        var written = await ComparisonReportGenerator.GenerateComparisonReportAsync(folder, reports, cancellationToken);
        return written.Match<CompareOutcome>(
            path => new CompareOutcome.Saved(reports, path.Value),
            failure => new CompareOutcome.Unwritable(reports, failure.Error));
    }

    private static Task<CompareOutcome> FailLoading(LoadError error)
    {
        var outcome = error.Match<CompareOutcome>(
            folderNotFound => new CompareOutcome.FolderNotFound(),
            unreadable => new CompareOutcome.Unreadable(unreadable.Reason));
        return Task.FromResult(outcome);
    }

    private static Task<CompareOutcome> FailNothingToCompare()
    {
        CompareOutcome nothing = new CompareOutcome.NothingToCompare();
        return Task.FromResult(nothing);
    }

    private Task<ExitCode> ShowRejectedAsync(string reason)
    {
        var ending = CompareOutput.DescribeRejected(reason);
        _screen.Print(ending.Lines);
        return Task.FromResult(ending.ExitCode);
    }
}
