using PerformanceTester.Reporting.Comparisons;
using PerformanceTester.Reporting.Tests.Files;

namespace PerformanceTester.Reporting.Tests.Comparisons;

public sealed class MetricsTests
{
    [Fact]
    public void Measure_ShouldAverageAndPeakTheSamples()
    {
        var report = Reports.WithSamples();

        var run = Metrics.Measure(report);
        Assert.Equal(25.06, run.Events.AvgRate);
        Assert.Equal(110, run.Api.AvgRate);
        Assert.Equal(16.1728, run.AverageCpu, 9);
        Assert.Equal(20, run.PeakCpu);
        Assert.Equal(41, run.PeakMemory);
        Assert.Equal(35, run.AverageSystemCpu);
        Assert.Equal(40, run.PeakSystemCpu);
        Assert.Equal(8050, run.AverageSystemMemory);
    }

    [Fact]
    public void Measure_WithoutSamples_ShouldCountZero()
    {
        var report = Reports.WithSamples() with { EventsThroughputSamples = [], ProcessResourceSamples = [], SystemResourceSamples = [] };

        var run = Metrics.Measure(report);
        Assert.Equal(0, run.Events.AvgRate);
        Assert.Equal(0, run.AverageCpu);
        Assert.Equal(0, run.PeakMemory);
        Assert.Equal(0, run.PeakSystemCpu);
    }
}
