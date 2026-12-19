using PerformanceTester.Reporting.Comparisons;

namespace PerformanceTester.Reporting.Tests.Comparisons;

public sealed class MarkdownTableTests
{
    [Fact]
    public void Lines_ShouldSortTheRunsBestFirstAndAwardMedals()
    {
        var goReport = Runs.Of("go", runtime: 30, cpu: 10);
        var rustReport = Runs.Of("rust", runtime: 20, cpu: 10);
        var pythonReport = Runs.Of("python", runtime: 40, cpu: 10);
        var bunReport = Runs.Of("bun", runtime: 50, cpu: 10);
        IReadOnlyList<RunMetrics> runs =
        [
            Metrics.Measure(goReport),
            Metrics.Measure(rustReport),
            Metrics.Measure(pythonReport),
            Metrics.Measure(bunReport),
        ];
        string[] expected =
        [
            "### Process CPU Usage (sorted by Avg CPU % - lower is better)",
            "",
            "| # | Process | Avg CPU % | Peak CPU % |",
            "|---|---------|-----------|------------|",
            "| 1 | go | 10.00 🥇 | 10.00 🥇 |",
            "| 2 | rust | 10.00 🥇 | 10.00 🥇 |",
            "| 3 | python | 10.00 🥇 | 10.00 🥇 |",
            "| 4 | bun | 10.00 🥇 | 10.00 🥇 |",
            "",
        ];

        var lines = MarkdownTable.Lines(Tables.Cpu, runs);
        Assert.Equal(expected, lines);
    }

    [Fact]
    public void Lines_ForTheRuns_ShouldRankTheRuntimeLowestFirst()
    {
        var goReport = Runs.Of("go", runtime: 30, cpu: 10);
        var rustReport = Runs.Of("rust", runtime: 20, cpu: 10);
        var pythonReport = Runs.Of("python", runtime: 40, cpu: 10);
        var bunReport = Runs.Of("bun", runtime: 50, cpu: 10);
        IReadOnlyList<RunMetrics> runs =
        [
            Metrics.Measure(goReport),
            Metrics.Measure(rustReport),
            Metrics.Measure(pythonReport),
            Metrics.Measure(bunReport),
        ];
        string[] expectedRows =
        [
            "| 1 | 2026-12-17 09:05:07 | rust | 20.00 🥇 | 100 | 30s | 1 |",
            "| 2 | 2026-12-17 09:05:07 | go | 30.00 🥈 | 100 | 30s | 1 |",
            "| 3 | 2026-12-17 09:05:07 | python | 40.00 🥉 | 100 | 30s | 1 |",
            "| 4 | 2026-12-17 09:05:07 | bun | 50.00 | 100 | 30s | 1 |",
        ];

        var lines = MarkdownTable.Lines(Tables.Runs, runs);
        Assert.Equal("|---|-----------------|---------|-------------|--------|--------------|---------|", lines[3]);
        Assert.Equal(expectedRows, lines.Skip(4).Take(4));
    }

    [Fact]
    public void Lines_ShouldEndWithTheNotesEachFollowedByABlankLine()
    {
        var goReport = Runs.Of("go", runtime: 30, cpu: 10);
        IReadOnlyList<RunMetrics> runs = [Metrics.Measure(goReport)];

        var lines = MarkdownTable.Lines(Tables.Events, runs);
        Assert.StartsWith("***CV%:", lines[^2]);
        Assert.Equal("", lines[^1]);
        Assert.Equal("", lines[^3]);
        Assert.StartsWith("**Std Dev:", lines[^4]);
    }

    [Fact]
    public void Lines_ForTheApi_ShouldShowTheMeasuredResponseTimesAndNoMedalWhenMissing()
    {
        var goReport = Runs.Of("go", runtime: 30, cpu: 10);
        var rustReport = Runs.Of("rust", runtime: 20, cpu: 10);
        var oldReport = Runs.Of("old", runtime: 40, cpu: 10);
        var goTimed = Runs.WithResponseTimes(goReport, average: 0.5, p95: 0.9, p99: 1.2);
        var rustTimed = Runs.WithResponseTimes(rustReport, average: 0.6, p95: 1.0, p99: 1.5);
        var oldUntimed = Runs.WithResponseTimes(oldReport, average: null, p95: null, p99: null);
        IReadOnlyList<RunMetrics> runs =
        [
            Metrics.Measure(goTimed),
            Metrics.Measure(rustTimed),
            Metrics.Measure(oldUntimed),
        ];
        string[] expectedTimes =
        [
            "0.500 🥇 | 0.900 🥇 | 1.200 🥇 |",
            "0.600 🥈 | 1.000 🥈 | 1.500 🥈 |",
            "N/A | N/A | N/A |",
        ];

        var lines = MarkdownTable.Lines(Tables.Api, runs);
        Assert.EndsWith("| Avg Response Time (ms)**** | P95 (ms) | P99 (ms) |", lines[2]);
        var times = lines.Skip(4).Take(3).Select(LastThreeCells);
        Assert.Equal(expectedTimes, times);
    }

    private static string LastThreeCells(string row)
    {
        var cells = row.Split(" | ");
        var lastThree = cells.TakeLast(3);
        return string.Join(" | ", lastThree);
    }
}
