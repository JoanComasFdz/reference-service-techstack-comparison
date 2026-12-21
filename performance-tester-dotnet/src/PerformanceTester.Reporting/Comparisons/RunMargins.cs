namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// How far each of a run's averages could be off, from the run's own samples (<see cref="Summaries.MeanMargin"/>), in
/// the value's unit; 0 where it can't be estimated. The successful requests and the CPU time per event and per call take
/// the relative margin of the rate and the CPU they are computed from.
/// </summary>
internal sealed record RunMargins(
    double EventsRate,
    double ApiRate,
    double WriteApiRate,
    double SuccessfulRequests,
    double WriteApiSuccessfulRequests,
    double AverageCpu,
    double EventsCpu,
    double ApiCpu,
    double CpuMsPerEvent,
    double CpuMsPerCall);
