using PerformanceTester.Orchestration.Summaries;
using PerformanceTester.Reporting;

namespace PerformanceTester.Orchestration.Tests.Summaries;

public sealed class SampleStatisticsTests
{
    private static readonly DateTime Start = new(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);

    private static ThroughputMetricSample Sample(double seconds, double rate, int count) => new()
    {
        Timestamp = Start.AddSeconds(seconds),
        ElapsedSeconds = seconds,
        Rate = rate,
        CumulativeCount = count,
    };

    [Fact]
    public void CalculateThroughputSummary_WhenNoSamples_ShouldKeepOnlyTheAverage()
    {
        var summary = SampleStatistics.CalculateThroughputSummary([], 250);
        Assert.Equal(250, summary.AvgRate);
        Assert.Equal(4, summary.AvgResponseTimeMs);
        Assert.Equal(0, summary.PeakRate);
        Assert.Equal(0, summary.TotalSamples);
    }

    [Fact]
    public void CalculateThroughputSummary_ShouldDescribeTheRatesButLeaveZerosOutOfTheMinimum()
    {
        // Four 1-second windows: 0, 10, 20 and 30 per second, 60 in 4 seconds.
        ThroughputMetricSample[] samples = [Sample(1, 0, 0), Sample(2, 10, 10), Sample(3, 20, 30), Sample(4, 30, 60)];

        var summary = SampleStatistics.CalculateThroughputSummary(samples, 15);
        Assert.Equal(10, summary.MinRate);
        Assert.Equal(30, summary.PeakRate);
        Assert.Equal(60, summary.TotalCount);
        Assert.Equal(4, summary.TotalSamples);
    }

    [Fact]
    public void CalculateThroughputSummary_ShouldTakeTheMeasuredAverageNotOneFromTheSamples()
    {
        // The samples alone would give 510 events/s after the first window; the test measured 454.545.
        ThroughputMetricSample[] samples = [Sample(1, 0.14, 201), Sample(2, 500, 701), Sample(3, 520, 1221)];

        var summary = SampleStatistics.CalculateThroughputSummary(samples, 454.545);
        Assert.Equal(454.55, summary.AvgRate);
        Assert.Equal(2.2, summary.AvgResponseTimeMs);
    }

    [Fact]
    public void CalculateResourceSummary_ShouldRoundToTwoDecimals()
    {
        double[] values = [1.111, 2.222, 3.333];

        var summary = SampleStatistics.CalculateResourceSummary(values, "%");
        Assert.Equal(2.22, summary.Avg);
        Assert.Equal(1.11, summary.Min);
        Assert.Equal(3.33, summary.Max);
        Assert.Equal("%", summary.Unit);
    }

    [Fact]
    public void CalculateAverage_WhenNoValues_ShouldBeNaN()
    {
        var average = SampleStatistics.CalculateAverage([]);
        Assert.True(double.IsNaN(average));
    }

    [Fact]
    public void CalculateMax_WhenNoValues_ShouldBeNaN()
    {
        var max = SampleStatistics.CalculateMax([]);
        Assert.True(double.IsNaN(max));
    }
}
