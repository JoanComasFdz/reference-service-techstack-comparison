using PerformanceTester.Reporting.Comparisons;

namespace PerformanceTester.Reporting.Tests.Comparisons;

public sealed class MonitorGapsTests
{
    [Fact]
    public void Incomplete_WhenTheReportPredatesTheCoverage_ShouldBeNone()
    {
        var go = Runs.Of("go", runtime: 30, cpu: 10);
        var report = go with { Monitoring = null };

        var incomplete = MonitorGaps.Incomplete(report);
        Assert.Empty(incomplete);
    }

    [Fact]
    public void Incomplete_WhenEveryMonitorCoveredTheWindow_ShouldBeNone()
    {
        var go = Runs.Of("go", runtime: 30, cpu: 10);
        var report = Runs.WithServiceCoverage(go, samples: 60, largestGap: MonitorGaps.MaxGapSeconds, stopReason: null);

        var incomplete = MonitorGaps.Incomplete(report);
        Assert.Empty(incomplete);
    }

    [Fact]
    public void Incomplete_WhenAMonitorLeftALongerGap_ShouldSaySo()
    {
        var go = Runs.Of("go", runtime: 30, cpu: 10);
        var report = Runs.WithServiceCoverage(go, samples: 40, largestGap: 10.04, stopReason: null);
        string[] expected = ["service process monitoring took no sample for 10.0 s (40 samples)"];

        var incomplete = MonitorGaps.Incomplete(report);
        Assert.Equal(expected, incomplete);
    }

    [Fact]
    public void Incomplete_WhenAMonitorStoppedOnItsOwn_ShouldSayWhyEvenWithoutALongGap()
    {
        var go = Runs.Of("go", runtime: 30, cpu: 10);
        var report = Runs.WithServiceCoverage(go, samples: 59, largestGap: 0.5, stopReason: "the process exited");
        string[] expected = ["service process monitoring stopped early (the process exited), after 59 samples; longest gap 0.5 s"];

        var incomplete = MonitorGaps.Incomplete(report);
        Assert.Equal(expected, incomplete);
    }
}
