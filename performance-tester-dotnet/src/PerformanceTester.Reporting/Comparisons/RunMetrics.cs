using PerformanceTester.Reporting.Summaries;

namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// What the comparison ranks for one run: its report, the summaries of its throughput, and the averages and peaks of
/// the service's and the machine's resources. A series without a sample counts as zero. The service's CPU is also
/// split by phase, and turned into the CPU time it spent per event and per API call (NaN when there is nothing to
/// divide by). Each throughput's ramp says whether the service was still warming up during that phase (see
/// <see cref="Ramp"/>).
/// </summary>
/// <remarks>
/// A run whose read or write API test was aborted (<see cref="WasAborted"/>) is shown but not ranked: its numbers are
/// partial.
/// </remarks>
internal sealed record RunMetrics(
    TestReport Report,
    ThroughputSummary Events,
    ThroughputSummary Api,
    ThroughputSummary WriteApi,
    double AverageCpu,
    double PeakCpu,
    double AverageMemory,
    double PeakMemory,
    double AverageSystemCpu,
    double PeakSystemCpu,
    double AverageSystemMemory,
    double EventsCpu,
    double ApiCpu,
    double CpuMsPerEvent,
    double CpuMsPerCall,
    double EventsRamp,
    double ApiRamp,
    double WriteApiRamp)
{
    /// <summary>Whether the run's read or write API test was aborted, so its numbers are partial.</summary>
    public bool WasAborted =>
        Report.Results.Phase3Api.WasAborted || Report.Results.Phase4WriteApi?.WasAborted == true;
}
