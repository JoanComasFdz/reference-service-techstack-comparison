using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Reporting.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions that the report and comparison files match the checked-in golden files (<see cref="GoldenFiles"/>).
/// </summary>
internal static class GoldenFileAssertions
{
    /// <summary>
    /// Asserts that writing <paramref name="report"/> to the empty <paramref name="directory"/> writes exactly the files
    /// of <c>GoldenFiles/{goldenName}/</c>, with the same text.
    /// </summary>
    public static async Task WritesTheGoldenFiles(
        this AssertingThat<ReportGenerator> assertingThat,
        string directory,
        TestReport report,
        string goldenName)
    {
        var folder = ResultsOutputFolder.Parse(directory).OrThrow();
        var written = await assertingThat.InstanceToAssert.GenerateReportAsync(folder, report);
        Assert.IsType<Result<Unit, string>.Success>(written);
        GoldenFiles.AssertMatch(goldenName, directory);
    }

    /// <summary>
    /// Asserts that comparing <paramref name="reports"/> in the empty <paramref name="directory"/> writes exactly the
    /// comparison of <c>GoldenFiles/{goldenName}/</c>, with the same text apart from when and on which .NET it was made.
    /// </summary>
    public static async Task WritesTheGoldenComparison(
        this AssertingThat<ComparisonReportGenerator> assertingThat,
        string directory,
        ReportsToCompare reports,
        string goldenName)
    {
        var folder = ResultsSourceFolder.Parse(directory).OrThrow();
        var written = await assertingThat.InstanceToAssert.GenerateComparisonReportAsync(folder, reports);
        Assert.IsType<Result<FilePath, string>.Success>(written);
        GoldenFiles.AssertMatch(goldenName, directory);
    }
}
