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
            "- **Fastest API Throughput:** go - 110.00 calls/s",
            "- **Most Stable Event Processing:** go - CV: 141.4%",
            "- **Most Stable API Throughput:** go - CV: 12.9%",
            "- **Lowest Average CPU Usage:** rust - 4.50%",
            "- **Lowest Peak Memory Usage:** rust - 12.50 MB",
            "",
        ];

        var lines = Highlights.Lines(runs);
        Assert.Equal(expected, lines);
    }
}
