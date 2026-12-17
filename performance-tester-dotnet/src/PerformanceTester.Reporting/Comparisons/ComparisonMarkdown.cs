using System.Globalization;

namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// The Markdown comparison of several runs, in the format of the original Python tester's
/// <c>compare_test_results.py</c>: the machine and the runs, then six tables ranking them with medals, then the
/// highlights. Nothing is written here.
/// </summary>
internal static class ComparisonMarkdown
{
    /// <summary>
    /// The comparison's file name, next to the reports': <c>test-report-{yyyyMMdd_HHmmss}-summary.md</c>, with the
    /// date of the latest run.
    /// </summary>
    /// <param name="reports">The runs compared; at least one.</param>
    public static string FileName(IReadOnlyList<TestReport> reports)
    {
        var latest = reports.Max(report => report.TestDate);
        var timestamp = latest.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
        return $"test-report-{timestamp}-summary.md";
    }

    /// <summary>The comparison's lines, the same in every culture.</summary>
    /// <param name="reports">The runs compared; at least one.</param>
    /// <param name="generatedAt">When the comparison is made (UTC).</param>
    /// <param name="runtimeVersion">The .NET version the comparison runs on.</param>
    public static IReadOnlyList<string> Lines(IReadOnlyList<TestReport> reports, DateTime generatedAt, System.Version runtimeVersion)
    {
        var runs = reports.Select(Metrics.Measure).ToList();
        var generated = Formatting.Date(generatedAt);
        var environment = TestEnvironment.Lines(reports, runtimeVersion);
        var overview = MarkdownTable.Lines(Tables.Runs, runs);
        var events = MarkdownTable.Lines(Tables.Events, runs);
        var api = MarkdownTable.Lines(Tables.Api, runs);
        var cpu = MarkdownTable.Lines(Tables.Cpu, runs);
        var memory = MarkdownTable.Lines(Tables.Memory, runs);
        var systemWide = MarkdownTable.Lines(Tables.SystemWide, runs);
        var highlights = Highlights.Lines(runs);
        return
        [
            "# Test Results Comparison Report",
            string.Empty,
            $"**Generated:** {generated}",
            string.Empty,
            .. environment,
            .. overview,
            "## Throughput Comparison",
            string.Empty,
            .. events,
            .. api,
            "## Resource Usage Comparison",
            string.Empty,
            .. cpu,
            .. memory,
            .. systemWide,
            .. highlights,
        ];
    }
}
