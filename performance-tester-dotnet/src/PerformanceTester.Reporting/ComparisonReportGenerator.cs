using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Files;
using PerformanceTester.Reporting.Comparisons;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Reporting;

/// <summary>
/// Writes the Markdown comparison of several runs to their results folder: the machine and the runs, six tables
/// ranking them with medals, and the highlights (<see cref="ComparisonMarkdown"/> decides its name and content).
/// </summary>
/// <remarks>
/// The reports come from <see cref="TestReportLoader"/>, parsed into <see cref="ReportsToCompare"/> (at least one), so
/// there is always something to compare. The comparison reads the clock and the .NET version, and
/// passes them in.
/// </remarks>
public static class ComparisonReportGenerator
{
    /// <summary>
    /// Writes the comparison of <paramref name="testReports"/> to <paramref name="sourceFolder"/>, as
    /// <c>test-report-{latest run's date}-summary.md</c>.
    /// </summary>
    /// <returns>The comparison's path; a failure, with the reason, when it can't be written.</returns>
    public static async Task<Result<FilePath, string>> GenerateComparisonReportAsync(
        ResultsSourceFolder sourceFolder,
        ReportsToCompare testReports,
        CancellationToken cancellationToken = default)
    {
        var generatedAt = DateTime.UtcNow;
        var lines = ComparisonMarkdown.Render(testReports, generatedAt, Environment.Version);
        var texts = lines.Select(line => line.Value);
        var fileName = ComparisonMarkdown.ToFileName(testReports);
        var path = Path.Combine(sourceFolder.Value, fileName);
        try
        {
            await File.WriteAllLinesAsync(path, texts, cancellationToken);
            // The file was just written there, so the path is valid.
            var written = FilePath.Parse(path).OrThrow();
            return new Result<FilePath, string>.Success(written);
        }
        catch (Exception ex) when (FileErrors.IsExpected(ex))
        {
            return new Result<FilePath, string>.Failure($"Couldn't write the comparison to {sourceFolder}: {ex.Message}");
        }
    }
}
