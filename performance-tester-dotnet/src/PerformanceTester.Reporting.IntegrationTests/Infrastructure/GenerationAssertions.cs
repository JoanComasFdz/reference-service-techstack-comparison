using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.Reporting.ValueObjects;
using Xunit.Sdk;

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
        written.ValueOr(reason => throw new XunitException($"Expected the report files to be written, but: {reason}"));
        return new ReportFiles(directory);
    }

    /// <summary>
    /// Asserts that a chart was drawn to a file that exists, and returns it.
    /// </summary>
    public static async Task<ChartPng> DrawsAChart(
        this AssertingThat<Task<Result<FilePath, string>>> assertingThat)
    {
        var drawn = await assertingThat.InstanceToAssert;
        var file = drawn.ValueOr(reason => throw new XunitException($"Expected the chart to be drawn, but: {reason}"));
        var path = file.Value;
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
        var file = written.ValueOr(reason => throw new XunitException($"Expected the comparison to be written, but: {reason}"));
        var path = file.Value;
        Assert.True(File.Exists(path), $"Comparison report file should exist: {path}");
        var markdown = await File.ReadAllTextAsync(path);
        return new ComparisonMarkdown(markdown);
    }

    /// <summary>
    /// Asserts that loading finds <paramref name="expectedCount"/> reports, and returns them.
    /// </summary>
    public static async Task<IReadOnlyList<TestReport>> LoadsReports(
        this AssertingThat<Task<Result<IReadOnlyList<TestReport>, LoadError>>> assertingThat,
        int expectedCount)
    {
        var loaded = await assertingThat.InstanceToAssert;
        var reports = loaded.ValueOr(reason => throw new XunitException($"Expected the reports to load, but: {reason}"));
        Assert.Equal(expectedCount, reports.Count);
        return reports;
    }

    /// <summary>
    /// Asserts that loading finds exactly one report, and returns it.
    /// </summary>
    public static async Task<TestReport> LoadsOneReport(
        this AssertingThat<Task<Result<IReadOnlyList<TestReport>, LoadError>>> assertingThat)
    {
        var loaded = await assertingThat.LoadsReports(1);
        return loaded[0];
    }

    /// <summary>
    /// Asserts that loading fails because a report can't be read, with a reason that contains
    /// <paramref name="expectedReason"/>: a failure value, not an exception.
    /// </summary>
    public static async Task FailsToLoad(
        this AssertingThat<Task<Result<IReadOnlyList<TestReport>, LoadError>>> assertingThat,
        string expectedReason)
    {
        var loaded = await assertingThat.InstanceToAssert;
        var failure = Assert.IsType<Result<IReadOnlyList<TestReport>, LoadError>.Failure>(loaded);
        var unreadable = Assert.IsType<LoadError.Unreadable>(failure.Error);
        Assert.Contains(expectedReason, unreadable.Reason);
    }

    /// <summary>
    /// Asserts that loading fails because <paramref name="expectedFolder"/> isn't there: a failure value, not an
    /// exception.
    /// </summary>
    public static async Task FailsBecauseTheFolderIsMissing(
        this AssertingThat<Task<Result<IReadOnlyList<TestReport>, LoadError>>> assertingThat,
        ResultsSourceFolder expectedFolder)
    {
        var loaded = await assertingThat.InstanceToAssert;
        var failure = Assert.IsType<Result<IReadOnlyList<TestReport>, LoadError>.Failure>(loaded);
        var notFound = Assert.IsType<LoadError.FolderNotFound>(failure.Error);
        Assert.Equal(expectedFolder, notFound.Folder);
    }
}
