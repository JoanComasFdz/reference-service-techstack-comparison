namespace PerformanceTester.Cli.E2E.Infrastructure.Disk;

public static class ResultsFolderSnapshotAssertions
{
    /// <summary>Every report one test run writes, all of the same run, and nothing else.</summary>
    public static AssertingThat<ResultsFolderSnapshot> HasTheReportsOfOneTestRun(
        this AssertingThat<ResultsFolderSnapshot> assertingThat)
    {
        var folder = assertingThat.InstanceToAssert;
        var runs = folder.FileNames.Select(ToRunName).Distinct().ToList();
        var written = folder.Files.Select(file => file.ToShownText()).Order();
        var ofATestRun = ReportFile.OfATestRun.Select(file => file.ToShownText()).Order();
        Assert.True(
            written.SequenceEqual(ofATestRun) && runs.Count == 1,
            $"The results folder has {FormatList(folder.FileNames)}, but the {ReportFile.OfATestRun.Count} reports " +
            "of one test run were expected.");
        return assertingThat;
    }

    public static AssertingThat<ResultsFolderSnapshot> HasAComparisonSummary(
        this AssertingThat<ResultsFolderSnapshot> assertingThat)
    {
        var folder = assertingThat.InstanceToAssert;
        var summary = new ReportFile.ComparisonSummary();
        Assert.True(
            folder.Files.Contains(summary),
            $"The results folder has {FormatList(folder.FileNames)}, but a comparison summary " +
            $"(\"…{summary.ToShownText()}\") was expected.");
        return assertingThat;
    }

    public static AssertingThat<ResultsFolderSnapshot> HasNoReports(this AssertingThat<ResultsFolderSnapshot> assertingThat)
    {
        var folder = assertingThat.InstanceToAssert;
        Assert.True(
            folder.FileNames.Count == 0,
            $"The results folder has {FormatList(folder.FileNames)}, but no report was expected.");
        return assertingThat;
    }

    // "test-report-20261216_124839-goreferenceservice.chart.png" → "test-report-20261216_124839-goreferenceservice"
    private static string ToRunName(string fileName) => fileName.Split('.')[0];

    private static string FormatList(IReadOnlyList<string> fileNames)
    {
        if (fileNames.Count == 0)
        {
            return "nothing";
        }

        var quoted = fileNames.Select(name => $"\"{name}\"");
        return string.Join(", ", quoted);
    }
}
