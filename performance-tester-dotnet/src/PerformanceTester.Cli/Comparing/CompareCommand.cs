using System.CommandLine;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PerformanceTester.Cli.Output;
using PerformanceTester.Reporting;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Cli.Commands;

/// <summary>
/// The 'compare' command generates comparison reports from test results.
/// </summary>
public static class CompareCommand
{
    internal static Command Create(RunWithHostDelegate runWithHost)
    {
        var folderOption = new Option<string>("--folder", "-f")
        {
            DefaultValueFactory = _ => "./test-results",
            Description = "Folder containing test result JSON files"
        };

        var command = new Command("compare", "Generate comparison report from test results")
        {
            folderOption
        };

        command.SetAction((parseResult, cancellationToken) =>
        {
            var consoleWriter = new ConsoleWriter();

            var folderResult = ResultsSourceFolder.Parse(parseResult.GetValue(folderOption)!);
            if (folderResult.IsFailure)
            {
                consoleWriter.WriteError(folderResult.FailureError);
                return Task.FromResult(1);
            }

            // Comparing reads report files: it needs reporting only, never RabbitMQ or PostgreSQL.
            return runWithHost(
                services => services.AddReporting(),
                (services, ct) => ExecuteAsync(
                    folderResult.SuccessValue,
                    services.GetRequiredService<ILogger<Program>>(),
                    consoleWriter,
                    services.GetRequiredService<TestReportLoader>(),
                    services.GetRequiredService<ComparisonReportGenerator>(),
                    ct),
                cancellationToken);
        });

        return command;
    }

    private static async Task<int> ExecuteAsync(
        ResultsSourceFolder folder,
        ILogger<Program> logger,
        ConsoleWriter consoleWriter,
        TestReportLoader reportLoader,
        ComparisonReportGenerator comparisonGenerator,
        CancellationToken cancellationToken)
    {
        try
        {
            var loaded = await reportLoader.LoadFromFolderAsync(folder, cancellationToken);
            return await loaded.Match(
                success => CompareAsync(success.Value, folder, consoleWriter, comparisonGenerator, cancellationToken),
                failure => Task.FromResult(ReportsUnreadable(failure.Error, consoleWriter)));
        }
        catch (OperationCanceledException)
        {
            consoleWriter.WriteWarning("Operation cancelled by user");
            return 130;
        }
        catch (Exception ex)
        {
            consoleWriter.WriteError($"Error generating comparison: {ex.Message}");
            logger.LogError(ex, "Failed to generate comparison report");
            return 1;
        }
    }

    private static Task<int> CompareAsync(
        IReadOnlyList<TestReport> loaded,
        ResultsSourceFolder folder,
        ConsoleWriter consoleWriter,
        ComparisonReportGenerator comparisonGenerator,
        CancellationToken cancellationToken)
    {
        var toCompare = ReportsToCompare.Parse(loaded);
        return toCompare.Match(
            success => WriteComparisonAsync(success.Value, folder, consoleWriter, comparisonGenerator, cancellationToken),
            _ => Task.FromResult(NothingToCompare(folder, consoleWriter)));
    }

    private static async Task<int> WriteComparisonAsync(
        ReportsToCompare testReports,
        ResultsSourceFolder folder,
        ConsoleWriter consoleWriter,
        ComparisonReportGenerator comparisonGenerator,
        CancellationToken cancellationToken)
    {
        consoleWriter.WriteInfo($"Loaded {testReports.Value.Count} test report(s)");
        var written = await comparisonGenerator.GenerateComparisonReportAsync(folder, testReports, cancellationToken);
        return written.Match(
            success => ComparisonSaved(success.Value, consoleWriter),
            failure => ComparisonUnwritable(failure.Error, consoleWriter));
    }

    private static int NothingToCompare(ResultsSourceFolder folder, ConsoleWriter consoleWriter)
    {
        consoleWriter.WriteWarning($"No test report files found in: {folder.Value}");
        consoleWriter.WriteLine("Run 'performance-tester test' first to generate reports.");
        return 1;
    }

    private static int ComparisonSaved(FilePath path, ConsoleWriter consoleWriter)
    {
        consoleWriter.WriteSuccess($"Comparison report saved to: {path}");
        return 0;
    }

    private static int ComparisonUnwritable(string reason, ConsoleWriter consoleWriter)
    {
        consoleWriter.WriteError($"Error writing the comparison: {reason}");
        return 1;
    }

    private static int ReportsUnreadable(string reason, ConsoleWriter consoleWriter)
    {
        consoleWriter.WriteError($"Error reading the reports: {reason}");
        return 1;
    }
}
