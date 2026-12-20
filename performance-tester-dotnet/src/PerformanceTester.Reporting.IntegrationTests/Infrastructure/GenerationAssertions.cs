using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Reporting.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions on the tasks the Reporting slice's generators and loader return: each checks that the call succeeds and
/// returns what it produced, for the assertions that follow.
/// </summary>
public static class GenerationAssertions
{
    /// <summary>
    /// Asserts that the report files were written to <paramref name="directory"/>, and returns them.
    /// </summary>
    public static async Task<ReportFiles> WritesTheReportFilesTo(
        this AssertingThat<Task<Result<Unit, string>>> assertingThat,
        string directory)
    {
        var written = await assertingThat.InstanceToAssert;
        var failureReason = written.IsFailure ? written.FailureError : string.Empty;
        Assert.True(written.IsSuccess, $"Expected the report files to be written, but: {failureReason}");
        return new ReportFiles(directory);
    }

    /// <summary>
    /// Asserts that a chart was drawn to a file that exists, and returns it.
    /// </summary>
    public static async Task<ChartPng> DrawsAChart(
        this AssertingThat<Task<Result<FilePath, string>>> assertingThat)
    {
        var drawn = await assertingThat.InstanceToAssert;
        var failureReason = drawn.IsFailure ? drawn.FailureError : string.Empty;
        Assert.True(drawn.IsSuccess, $"Expected the chart to be drawn, but: {failureReason}");
        var path = drawn.SuccessValue.Value;
        Assert.True(File.Exists(path), $"Chart PNG file should exist: {path}");
        return new ChartPng(path);
    }

    /// <summary>
    /// Asserts that a comparison was written to a file that exists, and returns its Markdown.
    /// </summary>
    public static async Task<ComparisonMarkdown> WritesAComparison(
        this AssertingThat<Task<Result<FilePath, string>>> assertingThat)
    {
        var written = await assertingThat.InstanceToAssert;
        var failureReason = written.IsFailure ? written.FailureError : string.Empty;
        Assert.True(written.IsSuccess, $"Expected the comparison to be written, but: {failureReason}");
        var path = written.SuccessValue.Value;
        Assert.True(File.Exists(path), $"Comparison report file should exist: {path}");
        var markdown = await File.ReadAllTextAsync(path);
        return new ComparisonMarkdown(markdown);
    }

    /// <summary>
    /// Asserts that loading finds <paramref name="expectedCount"/> reports, and returns them.
    /// </summary>
    public static async Task<IReadOnlyList<TestReport>> LoadsReports(
        this AssertingThat<Task<Result<IReadOnlyList<TestReport>, string>>> assertingThat,
        int expectedCount)
    {
        var loaded = await assertingThat.InstanceToAssert;
        var failureReason = loaded.IsFailure ? loaded.FailureError : string.Empty;
        Assert.True(loaded.IsSuccess, $"Expected the reports to load, but: {failureReason}");
        Assert.Equal(expectedCount, loaded.SuccessValue.Count);
        return loaded.SuccessValue;
    }

    /// <summary>
    /// Asserts that loading finds exactly one report, and returns it.
    /// </summary>
    public static async Task<TestReport> LoadsOneReport(
        this AssertingThat<Task<Result<IReadOnlyList<TestReport>, string>>> assertingThat)
    {
        var loaded = await assertingThat.LoadsReports(1);
        return loaded[0];
    }

    /// <summary>
    /// Asserts that loading fails, with a reason that contains <paramref name="expectedReason"/>: a failure value, not
    /// an exception.
    /// </summary>
    public static async Task FailsToLoad(
        this AssertingThat<Task<Result<IReadOnlyList<TestReport>, string>>> assertingThat,
        string expectedReason)
    {
        var loaded = await assertingThat.InstanceToAssert;
        var failure = Assert.IsType<Result<IReadOnlyList<TestReport>, string>.Failure>(loaded);
        Assert.Contains(expectedReason, failure.Error);
    }
}
