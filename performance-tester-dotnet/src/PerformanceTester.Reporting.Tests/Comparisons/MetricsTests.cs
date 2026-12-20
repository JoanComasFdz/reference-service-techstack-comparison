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
        Assert.Equal(50, run.Events.AvgRate); // 50 events in the second after the first sample
        Assert.Equal(120, run.Api.AvgRate); // 120 calls in the second after the first sample
        Assert.Equal(16.1728, run.AverageCpu, 9);
        Assert.Equal(20, run.PeakCpu);
        Assert.Equal(41, run.PeakMemory);
        Assert.Equal(35, run.AverageSystemCpu);
        Assert.Equal(40, run.PeakSystemCpu);
        Assert.Equal(8050, run.AverageSystemMemory);
    }

    [Fact]
    public void Measure_WithoutSamples_ShouldLeaveTheResourcesUnmeasured()
    {
        var report = Reports.WithSamples() with { EventsThroughputSamples = [], ProcessResourceSamples = [], SystemResourceSamples = [] };

        var run = Metrics.Measure(report);
        Assert.Equal(0, run.Events.AvgRate);
        Assert.True(double.IsNaN(run.AverageCpu));
        Assert.True(double.IsNaN(run.PeakCpu));
        Assert.True(double.IsNaN(run.AverageMemory));
        Assert.True(double.IsNaN(run.PeakMemory));
        Assert.True(double.IsNaN(run.PeakSystemCpu));
    }
}
