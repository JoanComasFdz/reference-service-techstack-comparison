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
        Assert.Equal(50, run.Events.AvgRate); // the stored 50.0004 events/s, rounded
        Assert.Equal(120, run.Api.AvgRate); // the stored 119.996 calls/s, rounded
        Assert.Equal(16.1728, run.AverageCpu, 9);
        Assert.Equal(20, run.PeakCpu);
        Assert.Equal(41, run.PeakMemory);
        Assert.Equal(35, run.AverageSystemCpu);
        Assert.Equal(40, run.PeakSystemCpu);
        Assert.Equal(8050, run.AverageSystemMemory);
    }

    [Fact]
    public void Measure_ShouldRankTheThroughputTheReportStores()
    {
        // The samples alone would give 50 events/s and 120 calls/s.
        var report = Reports.WithSamples();
        var consume = report.Results.Phase2Consume with { ThroughputEventsPerSec = 47.5 };
        var api = report.Results.Phase3Api with { ThroughputCallsPerSec = 101.25 };
        var results = report.Results with { Phase2Consume = consume, Phase3Api = api };
        var stored = report with { Results = results };

        var run = Metrics.Measure(stored);
        Assert.Equal(47.5, run.Events.AvgRate);
        Assert.Equal(101.25, run.Api.AvgRate);
    }

    [Fact]
    public void Measure_WithoutSamples_ShouldLeaveTheResourcesUnmeasured()
    {
        var report = Reports.WithSamples() with { EventsThroughputSamples = [], ProcessResourceSamples = [], SystemResourceSamples = [] };

        var run = Metrics.Measure(report);
        Assert.Equal(50, run.Events.AvgRate); // the stored throughput needs no sample
        Assert.Equal(0, run.Events.PeakRate);
        Assert.True(double.IsNaN(run.AverageCpu));
        Assert.True(double.IsNaN(run.PeakCpu));
        Assert.True(double.IsNaN(run.AverageMemory));
        Assert.True(double.IsNaN(run.PeakMemory));
        Assert.True(double.IsNaN(run.PeakSystemCpu));
    }
}
