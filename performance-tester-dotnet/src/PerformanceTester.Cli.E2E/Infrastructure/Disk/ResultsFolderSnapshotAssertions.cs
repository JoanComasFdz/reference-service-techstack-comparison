namespace PerformanceTester.Cli.E2E.Infrastructure.Disk;

public static class ResultsFolderSnapshotAssertions
{
    /// <summary>Every report one test run writes, all of the same run, and nothing else.</summary>
    public static AssertingThat<ResultsFolderSnapshot> HasTheReportsOfOneTestRun(
        this AssertingThat<ResultsFolderSnapshot> assertingThat)
    {
        var folder = assertingThat.InstanceToAssert;
        var runs = folder.FileNames.Select(RunOf).Distinct().ToList();
        Assert.True(
            folder.Files.Select(file => file.ToShownText()).Order().SequenceEqual(ReportFile.OfATestRun.Select(file => file.ToShownText()).Order()) && runs.Count == 1,
            $"The results folder has {Listed(folder.FileNames)}, but the {ReportFile.OfATestRun.Count} reports " +
            "of one test run were expected.");
        return assertingThat;
    }

    public static AssertingThat<ResultsFolderSnapshot> HasAComparisonSummary(
        this AssertingThat<ResultsFolderSnapshot> assertingThat)
    {
        var folder = assertingThat.InstanceToAssert;
        Assert.True(
            folder.Files.Contains(new ReportFile.ComparisonSummary()),
            $"The results folder has {Listed(folder.FileNames)}, but a comparison summary " +
            $"(\"…{new ReportFile.ComparisonSummary().ToShownText()}\") was expected.");
        return assertingThat;
    }

    public static AssertingThat<ResultsFolderSnapshot> HasNoReports(this AssertingThat<ResultsFolderSnapshot> assertingThat)
    {
        var folder = assertingThat.InstanceToAssert;
        Assert.True(
            folder.FileNames.Count == 0,
            $"The results folder has {Listed(folder.FileNames)}, but no report was expected.");
        return assertingThat;
    }

    // "test-report-20261216_124839-goreferenceservice.chart.png" → "test-report-20261216_124839-goreferenceservice"
    private static string RunOf(string fileName) => fileName.Split('.')[0];

    private static string Listed(IReadOnlyList<string> fileNames) =>
        fileNames.Count == 0 ? "nothing" : string.Join(", ", fileNames.Select(name => $"\"{name}\""));
}
