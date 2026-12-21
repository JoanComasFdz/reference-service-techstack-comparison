using System.Globalization;
using PerformanceTester.Reporting.Comparisons;

namespace PerformanceTester.Reporting.Tests.Comparisons;

public sealed class ComparisonMarkdownTests
{
    private static readonly DateTime GeneratedAt = new(2026, 12, 18, 7, 0, 1, DateTimeKind.Utc);
    private static readonly Version Runtime = new(11, 0, 1);

    [Fact]
    public void FileName_ShouldCarryTheLatestRunsDateInTheGregorianCalendar()
    {
        var first = Runs.Of("go", runtime: 30, cpu: 10);
        var later = first.TestDate.AddMinutes(5);
        var second = Runs.Of("rust", runtime: 20, cpu: 10) with { TestDate = later };
        var reports = Runs.ToCompare(second, first);
        var thai = CultureInfo.GetCultureInfo("th-TH");

        var fileName = Cultures.Under(thai, () => ComparisonMarkdown.FileName(reports));
        Assert.Equal("test-report-20261217_091007-summary.md", fileName);
    }

    [Fact]
    public void Lines_ShouldHaveTheSectionsInOrder()
    {
        var go = Runs.Of("go", runtime: 30, cpu: 10);
        var reports = Runs.ToCompare(go);
        string[] expected =
        [
            "# Test Results Comparison Report",
            "## Test Environment",
            "## Test Runs Overview (sorted by Runtime - not ranked)",
            "## Throughput Comparison",
            "### Event Processing Throughput (sorted by Avg - higher is better)",
            "### API Throughput (sorted by Avg - higher is better)",
            "## Resource Usage Comparison",
            "### Process CPU Usage (sorted by CPU ms/event - lower is better)",
            "### Process Memory Usage (sorted by Avg - lower is better)",
            "### System-Wide Metrics* (in run order - not ranked)",
            "## Performance Highlights",
        ];

        var lines = ComparisonMarkdown.Lines(reports, GeneratedAt, Runtime).Select(line => line.Value).ToList();
        var headings = lines.Where(line => line.StartsWith('#'));
        Assert.Equal(expected, headings);
        Assert.Equal("**Generated:** 2026-12-18 07:00:01 UTC", lines[2]);
    }

    [Fact]
    public void Lines_WhenARunHasAWriteTest_ShouldRankOnlyTheRunsThatHaveOne()
    {
        var goRun = Runs.Of("go", runtime: 30, cpu: 10);
        var go = Runs.WithWriteTest(goRun, requests: 600, rate: 300);
        var rustRun = Runs.Of("rust", runtime: 20, cpu: 10);
        var rust = Runs.WithWriteTest(rustRun, requests: 900, rate: 450);
        var old = Runs.Of("python", runtime: 40, cpu: 10);
        var reports = Runs.ToCompare(go, rust, old);

        var lines = ComparisonMarkdown.Lines(reports, GeneratedAt, Runtime).Select(line => line.Value).ToList();
        var heading = lines.IndexOf("### Write API Throughput (sorted by Avg - higher is better)");
        Assert.True(heading > lines.IndexOf("### API Throughput (sorted by Avg - higher is better)"));
        var rows = lines.Skip(heading + 4).TakeWhile(line => line.StartsWith('|')).ToList();
        Assert.Equal(2, rows.Count);
        Assert.StartsWith("| 1 | rust | ", rows[0]);
        Assert.StartsWith("| 2 | go | ", rows[1]);
        Assert.Contains("- **Fastest Write API Throughput:** rust - 450.00 calls/s", lines);
    }

    [Fact]
    public void Lines_WhenARunRecordedItsWarmup_ShouldShowOnlyTheRunsThatDid()
    {
        var goRun = Runs.Of("go", runtime: 30, cpu: 10);
        var go = Runs.WithWarmup(goRun);
        var old = Runs.Of("python", runtime: 40, cpu: 10);
        var reports = Runs.ToCompare(go, old);

        var lines = ComparisonMarkdown.Lines(reports, GeneratedAt, Runtime).Select(line => line.Value).ToList();
        var heading = lines.IndexOf("### Warmup: Time to Steady State (sorted by Total - lower is better)");
        Assert.True(heading > lines.IndexOf("### API Throughput (sorted by Avg - higher is better)"));
        var rows = lines.Skip(heading + 4).TakeWhile(line => line.StartsWith('|')).ToList();
        Assert.Single(rows);
        Assert.StartsWith("| 1 | go | 78.75 ", rows[0]);
    }

    [Fact]
    public void Lines_WhenNoRunRecordedItsWarmup_ShouldLeaveTheWarmupOut()
    {
        var old = Runs.Of("python", runtime: 40, cpu: 10);
        var reports = Runs.ToCompare(old);

        var lines = ComparisonMarkdown.Lines(reports, GeneratedAt, Runtime).Select(line => line.Value).ToList();
        Assert.DoesNotContain(lines, line => line.StartsWith("### Warmup", StringComparison.Ordinal));
    }

    [Fact]
    public void Lines_ShouldBeTheSameInEveryCulture()
    {
        var go = Runs.Of("go", runtime: 30.5, cpu: 10.25);
        var rust = Runs.Of("rust", runtime: 20.75, cpu: 4.5);
        var reports = Runs.ToCompare(go, rust);
        var invariant = Cultures.Under(CultureInfo.InvariantCulture, () => ComparisonMarkdown.Lines(reports, GeneratedAt, Runtime));

        var german = Cultures.Under(Cultures.German, () => ComparisonMarkdown.Lines(reports, GeneratedAt, Runtime));
        Assert.Equal(invariant, german);
        var germanTexts = german.Select(line => line.Value);
        Assert.Contains("| 1 | 2026-12-17 09:05:07 | rust | 20.75 | 100 | 30s | 1 |", germanTexts);
    }

    [Fact]
    public void Lines_WhenARunWasAborted_ShouldNameItAndWhyBelowTheOverview()
    {
        var go = Runs.Of("go", runtime: 30, cpu: 10);
        var abortedRun = Runs.Of("rust", runtime: 2, cpu: 1);
        var rust = Runs.Aborted(abortedRun, "Aborting: 5 consecutive\nfailures detected");
        var reports = Runs.ToCompare(go, rust);

        var lines = ComparisonMarkdown.Lines(reports, GeneratedAt, Runtime).Select(line => line.Value).ToList();
        var warning = lines.FindIndex(line => line.StartsWith("**⚠️ Aborted runs:**", StringComparison.Ordinal));
        Assert.True(warning > lines.IndexOf("## Test Runs Overview (sorted by Runtime - not ranked)"));
        Assert.True(warning < lines.IndexOf("## Throughput Comparison"));
        Assert.Equal("- rust: read API test aborted (Aborting: 5 consecutive failures detected)", lines[warning + 2]);
        Assert.Contains("| 1 | 2026-12-17 09:05:07 | rust (aborted) | 2.00 | 100 | 30s | 1 |", lines);
    }

    [Fact]
    public void Lines_WhenARunFailedTooManyReads_ShouldNameItAndHowManyBelowTheOverview()
    {
        var go = Runs.Of("go", runtime: 30, cpu: 10);
        var failingRun = Runs.Of("rust", runtime: 2, cpu: 1);
        var rust = Runs.WithReadErrors(failingRun, requests: 3000, failed: 1350);
        var reports = Runs.ToCompare(go, rust);

        var lines = ComparisonMarkdown.Lines(reports, GeneratedAt, Runtime).Select(line => line.Value).ToList();
        var warning = lines.FindIndex(line => line.StartsWith("**⚠️ Runs with failed requests:** more than 0.1 %", StringComparison.Ordinal));
        Assert.True(warning > lines.IndexOf("## Test Runs Overview (sorted by Runtime - not ranked)"));
        Assert.True(warning < lines.IndexOf("## Throughput Comparison"));
        Assert.Equal("- rust: 1350 of 3000 (45.00 %) read API requests failed", lines[warning + 2]);
        Assert.Contains("| 1 | 2026-12-17 09:05:07 | rust (errors) | 2.00 | 100 | 30s | 1 |", lines);
    }

    [Fact]
    public void Lines_WhenNoRunWasAborted_ShouldHaveNoAbortWarning()
    {
        var go = Runs.Of("go", runtime: 30, cpu: 10);
        var reports = Runs.ToCompare(go);

        var lines = ComparisonMarkdown.Lines(reports, GeneratedAt, Runtime).Select(line => line.Value).ToList();
        Assert.DoesNotContain(lines, line => line.Contains("Aborted runs", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Contains("Runs with failed requests", StringComparison.Ordinal));
    }

    [Fact]
    public void Lines_WhenAReportHoldsALineBreak_ShouldThrow()
    {
        // Text is cleaned where it enters; a report built in memory with a line break is a bug in its caller.
        var broken = Runs.Of("my\nservice", runtime: 30, cpu: 10);
        var reports = Runs.ToCompare(broken);

        Assert.Throws<InvalidOperationException>(() => ComparisonMarkdown.Lines(reports, GeneratedAt, Runtime));
    }
}
