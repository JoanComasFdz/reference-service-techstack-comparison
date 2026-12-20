using PerformanceTester.Reporting.Summaries;

namespace PerformanceTester.Reporting.Tests.Summaries;

public sealed class SampleStatisticsTests
{
    [Fact]
    public void CalculateThroughputSummary_WhenNoSamples_ShouldBeZero()
    {
        var summary = SampleStatistics.CalculateThroughputSummary<double>([], rate => rate, _ => 0);
        Assert.Equal(0, summary.AvgRate);
        Assert.Equal(0, summary.TotalSamples);
    }

    [Fact]
    public void CalculateThroughputSummary_ShouldAverageEveryRateButLeaveZerosOutOfTheMinimum()
    {
        double[] rates = [0, 10, 20, 30];

        var summary = SampleStatistics.CalculateThroughputSummary(rates, rate => rate, rate => (int)rate);
        Assert.Equal(15, summary.AvgRate);
        Assert.Equal(10, summary.MinRate);
        Assert.Equal(30, summary.PeakRate);
        Assert.Equal(30, summary.TotalCount);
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
