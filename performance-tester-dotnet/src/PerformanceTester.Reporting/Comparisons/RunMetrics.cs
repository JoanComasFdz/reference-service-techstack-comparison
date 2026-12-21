using PerformanceTester.Reporting.Summaries;

namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// What the comparison ranks for one run: its report, the summaries of its throughput, and the averages and peaks of
/// the service's and the machine's resources. A series without a sample counts as zero. The service's CPU is also
/// split by phase, and turned into the CPU time it spent per event and per API call (NaN when there is nothing to
/// divide by). Each throughput's ramp says whether the service was still warming up during that phase (see
/// <see cref="Ramp"/>). <see cref="Margins"/> says how far each ranked average could be off.
/// </summary>
/// <remarks>
/// A run whose read or write API test was aborted (<see cref="WasAborted"/>) is shown but not ranked: its numbers are
/// partial. Nor is a run whose read or write API test failed more than <see cref="MaxErrorPercent"/> of its requests
/// (<see cref="HasTooManyErrors"/>): a failing service isn't a fast one (see <see cref="IsRanked"/>).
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
    double WriteApiRamp,
    RunMargins Margins)
{
    /// <summary>
    /// The most failed requests, as a percentage of an API test's requests, that a ranked run may have. Load-testing
    /// practice tolerates about this many; above it, the service is failing rather than slow.
    /// </summary>
    public const double MaxErrorPercent = 0.1;

    /// <summary>Whether the run's read or write API test was aborted, so its numbers are partial.</summary>
    public bool WasAborted =>
        Report.Results.Phase3Api.WasAborted || Report.Results.Phase4WriteApi?.WasAborted == true;

    /// <summary>
    /// Whether the run's read or write API test failed more than <see cref="MaxErrorPercent"/> of its requests.
    /// </summary>
    public bool HasTooManyErrors =>
        ErrorPercent(Report.Results.Phase3Api) > MaxErrorPercent
        || (Report.Results.Phase4WriteApi is { } write && ErrorPercent(write) > MaxErrorPercent);

    /// <summary>
    /// Whether the run takes part in the medals, podiums and highlights: neither aborted nor failing too many requests.
    /// It is shown either way.
    /// </summary>
    public bool IsRanked => !WasAborted && !HasTooManyErrors;

    /// <summary>
    /// The read API test's failed requests as a percentage of its requests, from the counts: the report's
    /// <see cref="ApiResults.ErrorPercentage"/> is rounded to one decimal, too coarse for <see cref="MaxErrorPercent"/>.
    /// </summary>
    public double ApiErrorPercent => ErrorPercent(Report.Results.Phase3Api);

    /// <summary>The write API test's failed requests as a percentage of its requests; NaN without a write test.</summary>
    public double WriteApiErrorPercent =>
        Report.Results.Phase4WriteApi is { } write ? ErrorPercent(write) : double.NaN;

    /// <summary>The failed requests as a percentage of the requests; zero with no request.</summary>
    public static double ErrorPercent(ApiResults api) =>
        api.TotalRequests > 0 ? api.ErrorCount * 100.0 / api.TotalRequests : 0;
}
