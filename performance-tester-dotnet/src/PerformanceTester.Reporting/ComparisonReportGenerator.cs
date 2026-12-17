using PerformanceTester.Functional;
using PerformanceTester.Reporting.Comparisons;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Reporting;

/// <summary>
/// Writes the Markdown comparison of several runs to their results folder: the machine and the runs, six tables
/// ranking them with medals, and the highlights (<see cref="ComparisonMarkdown"/> decides its name and content).
/// </summary>
/// <remarks>
/// The reports come from <see cref="TestReportLoader"/>. The comparison reads the clock and the .NET version, and
/// passes them in.
/// </remarks>
public sealed class ComparisonReportGenerator
{
    /// <summary>
    /// Writes the comparison of <paramref name="testReports"/> to <paramref name="sourceFolder"/>, as
    /// <c>test-report-{latest run's date}-summary.md</c>.
    /// </summary>
    /// <returns>The comparison's path; a failure, with the reason, when it can't be written.</returns>
    /// <exception cref="ArgumentException">When <paramref name="testReports"/> is empty: there is nothing to compare,
    /// and the caller checks it first.</exception>
    public async Task<Result<string, string>> GenerateComparisonReportAsync(
        ResultsSourceFolder sourceFolder,
        IReadOnlyList<TestReport> testReports,
        CancellationToken cancellationToken = default)
    {
        if (testReports.Count == 0)
        {
            throw new ArgumentException("Test reports collection cannot be empty.", nameof(testReports));
        }

        var generatedAt = DateTime.UtcNow;
        var lines = ComparisonMarkdown.Lines(testReports, generatedAt, Environment.Version);
        var fileName = ComparisonMarkdown.FileName(testReports);
        var path = Path.Combine(sourceFolder.Value, fileName);
        try
        {
            await File.WriteAllLinesAsync(path, lines, cancellationToken);
            return new Result<string, string>.Success(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new Result<string, string>.Failure($"Couldn't write the comparison to {sourceFolder}: {ex.Message}");
        }
    }
}
