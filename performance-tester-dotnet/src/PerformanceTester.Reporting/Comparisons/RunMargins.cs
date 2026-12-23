namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// How far each of a run's averages could be off, from the run's own samples as the test stored them (<see cref="RunSummary"/>), in
/// the value's unit; NaN where it can't be estimated (unknown, not 0: <see cref="Medals"/>). The CPU time per event, per read call and per write call take the relative margin of the CPU
/// they are computed from. The CPU % itself is not ranked, so has no margin.
/// </summary>
internal sealed record RunMargins(
    double EventsRate,
    double ApiRate,
    double WriteApiRate,
    double CpuMsPerEvent,
    double CpuMsPerCall,
    double CpuMsPerWrite);
