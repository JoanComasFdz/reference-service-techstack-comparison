using PerformanceTester.Reporting.Comparisons;

namespace PerformanceTester.Reporting.Tests.Comparisons;

public sealed class MonitorGapsTests
{
    [Fact]
    public void DescribeIncomplete_WhenTheReportPredatesTheCoverage_ShouldBeNone()
    {
        var go = Runs.Of("go", runtime: 30, cpu: 10);
        var report = go with { Monitoring = null };

        var incomplete = MonitorGaps.DescribeIncomplete(report);
        Assert.Empty(incomplete);
    }

    [Fact]
    public void DescribeIncomplete_WhenEveryMonitorCoveredTheWindow_ShouldBeNone()
    {
        var go = Runs.Of("go", runtime: 30, cpu: 10);
        var report = Runs.WithServiceCoverage(go, samples: 60, largestGap: MonitorGaps.MaxGapSeconds, stopReason: null);

        var incomplete = MonitorGaps.DescribeIncomplete(report);
        Assert.Empty(incomplete);
    }

    [Fact]
    public void DescribeIncomplete_WhenAMonitorLeftALongerGap_ShouldSaySo()
    {
        var go = Runs.Of("go", runtime: 30, cpu: 10);
        var report = Runs.WithServiceCoverage(go, samples: 40, largestGap: 10.04, stopReason: null);
        string[] expected = ["service process monitoring took no sample for 10.0 s (40 samples)"];

        var incomplete = MonitorGaps.DescribeIncomplete(report);
        Assert.Equal(expected, incomplete);
    }

    [Fact]
    public void DescribeIncomplete_WhenAMonitorStoppedOnItsOwn_ShouldSayWhyEvenWithoutALongGap()
    {
        var go = Runs.Of("go", runtime: 30, cpu: 10);
        var report = Runs.WithServiceCoverage(go, samples: 59, largestGap: 0.5, stopReason: "the process exited");
        string[] expected = ["service process monitoring stopped early (the process exited), after 59 samples; longest gap 0.5 s"];

        var incomplete = MonitorGaps.DescribeIncomplete(report);
        Assert.Equal(expected, incomplete);
    }

    [Fact]
    public void DescribeIncomplete_WhenOnlyAContainerMonitorStoppedOrLeftAGap_ShouldBeNone()
    {
        // None of the containers' figures is ranked, so their gaps leave the ranking right.
        var go = Runs.Of("go", runtime: 30, cpu: 10);
        var covered = Runs.WithServiceCoverage(go, samples: 60, largestGap: 0.5, stopReason: null);
        var monitoring = covered.Monitoring!;
        var gaveUp = monitoring.RabbitMq with { StopReason = "Docker monitoring gave up: 10 attempts failed", LargestGapSeconds = 20 };
        var gap = monitoring.Postgres with { LargestGapSeconds = 12 };
        var containers = monitoring with { RabbitMq = gaveUp, Postgres = gap };
        var report = covered with { Monitoring = containers };

        var incomplete = MonitorGaps.DescribeIncomplete(report);
        Assert.Empty(incomplete);
    }
}
