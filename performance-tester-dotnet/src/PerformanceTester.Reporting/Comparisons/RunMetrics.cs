using PerformanceTester.Reporting.Summaries;

namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// What the comparison ranks for one run: its report, the summaries of its throughput, and the averages and peaks of
/// the service's and the machine's resources. A series without a sample counts as zero.
/// </summary>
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
    double AverageSystemMemory);
