using PerformanceTester.Reporting.Summaries;

namespace PerformanceTester.Reporting;

/// <summary>
/// Computes, once, what a report stores besides what the run measured: the figures the comparison ranks and the chart
/// shows (<see cref="RunSummary"/>) and how completely each monitor sampled the measured window
/// (<see cref="MonitoringCoverage"/>). Pure code with no dependencies, so it is called directly, not injected.
/// </summary>
public static class ReportSummaries
{
    /// <summary>
    /// <paramref name="measured"/>, a report holding what the run measured, with its <see cref="TestReport.Summary"/>
    /// and <see cref="TestReport.Monitoring"/>, from its samples and <paramref name="stops"/>.
    /// </summary>
    public static TestReport Complete(TestReport measured, MonitorStopReasons stops)
    {
        var summary = RunSummaries.Summarize(measured);
        var monitoring = Coverage.Calculate(measured, stops);
        return measured with { Summary = summary, Monitoring = monitoring };
    }
}
