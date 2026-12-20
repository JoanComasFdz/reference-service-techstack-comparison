using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.IntegrationTesting;
using PerformanceTester.Reporting.ValueObjects;
using Xunit;

namespace PerformanceTester.Reporting.IntegrationTests.Infrastructure;

/// <summary>
/// Custom assertion extensions for Reporting integration tests.
/// Follows Asserting.That pattern (see CLAUDE.md).
/// </summary>
internal static class ReportingAssertions
{
    /// <summary>
    /// Asserts that the comparison of <paramref name="reports"/> is written to <paramref name="folder"/> as
    /// <paramref name="expectedFileName"/>, and lists every run's service.
    /// </summary>
    public static async Task WritesTheComparisonAs(
        this AssertingThat<ComparisonReportGenerator> assertingThat,
        ResultsSourceFolder folder,
        ReportsToCompare reports,
        string expectedFileName)
    {
        var expectedPath = Path.Combine(folder.Value, expectedFileName);
        var written = await assertingThat.InstanceToAssert.GenerateComparisonReportAsync(folder, reports);
        var path = written.OrThrow().Value;
        Assert.Equal(expectedPath, path);
        var markdown = await File.ReadAllTextAsync(path);
        Assert.All(reports.Value, report => Assert.Contains($"| {report.MonitoredProcess.Name} |", markdown));
    }

    /// <summary>
    /// Asserts that writing the comparison to <paramref name="folder"/> fails with <paramref name="expectedReason"/>:
    /// a failure value, not an exception.
    /// </summary>
    public static async Task FailsToWriteTheComparison(
        this AssertingThat<ComparisonReportGenerator> assertingThat,
        ResultsSourceFolder folder,
        ReportsToCompare reports,
        string expectedReason)
    {
        var written = await assertingThat.InstanceToAssert.GenerateComparisonReportAsync(folder, reports);
        var failure = Assert.IsType<Result<FilePath, string>.Failure>(written);
        Assert.Contains(expectedReason, failure.Error);
    }
}
