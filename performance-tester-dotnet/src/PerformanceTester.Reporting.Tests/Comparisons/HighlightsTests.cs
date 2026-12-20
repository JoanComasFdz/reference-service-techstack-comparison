using PerformanceTester.Reporting.Comparisons;

namespace PerformanceTester.Reporting.Tests.Comparisons;

public sealed class HighlightsTests
{
    [Fact]
    public void Lines_ShouldNameTheBestRunOnEachMeasure()
    {
        var goReport = Runs.Of("go", runtime: 30, cpu: 10);
        var go = Metrics.Measure(goReport);
        var fasterEvents = go.Events with { AvgRate = 900, CvRate = 150 };
        var rustReport = Runs.Of("rust", runtime: 20, cpu: 4.5);
        var rust = Metrics.Measure(rustReport) with { Events = fasterEvents, PeakMemory = 12.5 };
        IReadOnlyList<RunMetrics> runs = [go, rust];
        string[] expected =
        [
            "## Performance Highlights",
            "",
            "- **Fastest Event Processing:** rust - 900.00 events/s",
            "- **Fastest API Throughput:** go - 120.00 calls/s",
            "- **Lowest Average CPU Usage:** rust - 4.50%",
            "- **Lowest Peak Memory Usage:** rust - 12.50 MB",
            "",
        ];

        var lines = Highlights.Lines(runs);
        Assert.Equal(expected, lines);
    }

    [Fact]
    public void Lines_WhenARunHasNoProcessSamples_ShouldNotGiveItTheLowestCpuOrMemory()
    {
        var goReport = Runs.Of("go", runtime: 30, cpu: 10);
        var unmeasuredReport = Runs.Of("unmeasured", runtime: 20, cpu: 1) with { ProcessResourceSamples = [] };
        IReadOnlyList<RunMetrics> runs =
        [
            Metrics.Measure(unmeasuredReport),
            Metrics.Measure(goReport),
        ];

        var lines = Highlights.Lines(runs);
        Assert.Contains("- **Lowest Average CPU Usage:** go - 10.00%", lines);
        Assert.Contains("- **Lowest Peak Memory Usage:** go - 41.00 MB", lines);
    }

    [Fact]
    public void Lines_WhenNoRunHasProcessSamples_ShouldSayNotMeasured()
    {
        var unmeasuredReport = Runs.Of("unmeasured", runtime: 20, cpu: 1) with { ProcessResourceSamples = [] };
        var run = Metrics.Measure(unmeasuredReport);
        IReadOnlyList<RunMetrics> runs = [run];

        var lines = Highlights.Lines(runs);
        Assert.Contains("- **Lowest Average CPU Usage:** not measured", lines);
        Assert.Contains("- **Lowest Peak Memory Usage:** not measured", lines);
    }
}
