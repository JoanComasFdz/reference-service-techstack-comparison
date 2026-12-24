using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Files;
using PerformanceTester.Reporting.Files;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Reporting;

/// <summary>
/// Writes a test's report to the results folder as one JSON file (<see cref="ReportFiles"/> decides its name and
/// content).
/// </summary>
public static class ReportGenerator
{
    /// <summary>
    /// Writes the report's file to <paramref name="outputFolder"/>, creating it if needed.
    /// </summary>
    /// <returns>A failure, with the reason, when the folder or the file can't be written.</returns>
    public static async Task<Result<Unit, string>> GenerateReportAsync(
        ResultsOutputFolder outputFolder,
        TestReport testReport,
        CancellationToken cancellationToken = default)
    {
        var file = ReportFiles.Write(testReport);
        try
        {
            Directory.CreateDirectory(outputFolder.Value);
            var path = Path.Combine(outputFolder.Value, file.Name);
            await File.WriteAllTextAsync(path, file.Json, cancellationToken);
            return new Result<Unit, string>.Success(Unit.Value);
        }
        catch (Exception ex) when (FileErrors.IsExpected(ex))
        {
            return new Result<Unit, string>.Failure($"Couldn't write the report to {outputFolder}: {ex.Message}");
        }
    }
}
