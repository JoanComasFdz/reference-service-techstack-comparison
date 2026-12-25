using PerformanceTester.Functional;

namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// How far each of a run's averages could be off, from the run's own samples as the test stored them (<see cref="RunSummary"/>), in
/// the value's unit; none where it can't be estimated (unknown, not 0: <see cref="Medals"/>). The CPU time per event, per read call and per write call take the relative margin of the CPU
/// they are computed from. The CPU % itself is not ranked, so has no margin.
/// </summary>
internal sealed record RunMargins(
    Option<double> EventsRate,
    Option<double> ApiRate,
    Option<double> WriteApiRate,
    Option<double> CpuMsPerEvent,
    Option<double> CpuMsPerCall,
    Option<double> CpuMsPerWrite);
