using PerformanceTester.Reporting.Summaries;

namespace PerformanceTester.Reporting.Tests.Summaries;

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
    public void CalculateThroughputSummary_WhenNoSamples_ShouldBeZero()
    {
        var summary = SampleStatistics.CalculateThroughputSummary([]);
        Assert.Equal(0, summary.AvgRate);
        Assert.Equal(0, summary.TotalSamples);
    }

    [Fact]
    public void CalculateThroughputSummary_ShouldDescribeTheRatesButLeaveZerosOutOfTheMinimum()
    {
        // Four 1-second windows: 0, 10, 20 and 30 per second, 60 in 4 seconds.
        ThroughputMetricSample[] samples = [Sample(1, 0, 0), Sample(2, 10, 10), Sample(3, 20, 30), Sample(4, 30, 60)];

        var summary = SampleStatistics.CalculateThroughputSummary(samples);
        Assert.Equal(10, summary.MinRate);
        Assert.Equal(30, summary.PeakRate);
        Assert.Equal(60, summary.TotalCount);
        Assert.Equal(4, summary.TotalSamples);
    }

    [Fact]
    public void CalculateThroughputSummary_ShouldAverageTheCountOverTheTimeCovered()
    {
        // After the first sample: 400 events in a 1-second window, then 100 in a 0.1-second one: 500 events in 1.1 s.
        // The unweighted mean of those two rates would be 700.
        ThroughputMetricSample[] samples = [Sample(1.0, 500, 500), Sample(2.0, 400, 900), Sample(2.1, 1000, 1000)];

        var summary = SampleStatistics.CalculateThroughputSummary(samples);
        Assert.Equal(454.55, summary.AvgRate);
        Assert.Equal(2.2, summary.AvgResponseTimeMs);
    }

    [Fact]
    public void CalculateOverallRate_ShouldLeaveTheFirstWindowOut()
    {
        // A first window that spans idle time before the run (0.14 events/s) doesn't drag the rate down.
        ThroughputMetricSample[] samples = [Sample(1, 0.14, 201), Sample(2, 500, 701), Sample(3, 520, 1221)];

        var rate = SampleStatistics.CalculateOverallRate(samples);
        Assert.Equal(510, rate, precision: 9);
    }

    [Fact]
    public void CalculateOverallRate_WithOneSample_ShouldBeItsRate()
    {
        ThroughputMetricSample[] samples = [Sample(0.2, 250, 50)];

        var rate = SampleStatistics.CalculateOverallRate(samples);
        Assert.Equal(250, rate, precision: 9);
    }

    [Fact]
    public void CalculateOverallRate_WhenNothingWasCounted_ShouldBeZero()
    {
        ThroughputMetricSample[] samples = [Sample(1, 0, 0)];

        var rate = SampleStatistics.CalculateOverallRate(samples);
        Assert.Equal(0, rate);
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
