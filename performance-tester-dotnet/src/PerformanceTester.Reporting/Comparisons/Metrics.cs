using PerformanceTester.Reporting.Summaries;

namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// Measures a run for the comparison, from its report's samples.
/// </summary>
internal static class Metrics
{
    /// <summary>
    /// The throughput summaries (rounded as in the report's files) and the averages and peaks of the service's CPU and
    /// memory and of the machine's CPU and memory (not rounded).
    /// </summary>
    public static RunMetrics Measure(TestReport report)
    {
        var events = SampleStatistics.CalculateThroughputSummary(report.EventsThroughputSamples, sample => sample.Rate, sample => sample.CumulativeCount);
        var api = SampleStatistics.CalculateThroughputSummary(report.ApiThroughputSamples, sample => sample.Rate, sample => sample.CumulativeCount);
        var writeApi = SampleStatistics.CalculateThroughputSummary(report.WriteApiThroughputSamples, sample => sample.Rate, sample => sample.CumulativeCount);
        var cpu = report.ProcessResourceSamples.Select(sample => sample.CpuPercent).ToList();
        var memory = report.ProcessResourceSamples.Select(sample => sample.MemoryRssMb).ToList();
        var systemCpu = report.SystemResourceSamples.Select(sample => sample.CpuPercent).ToList();
        var systemMemory = report.SystemResourceSamples.Select(sample => sample.MemoryUsedMb).ToList();
        var averageCpu = SampleStatistics.CalculateAverage(cpu);
        var peakCpu = SampleStatistics.CalculateMax(cpu);
        var averageMemory = SampleStatistics.CalculateAverage(memory);
        var peakMemory = SampleStatistics.CalculateMax(memory);
        var averageSystemCpu = SampleStatistics.CalculateAverage(systemCpu);
        var peakSystemCpu = SampleStatistics.CalculateMax(systemCpu);
        var averageSystemMemory = SampleStatistics.CalculateAverage(systemMemory);
        return new RunMetrics(
            report,
            events,
            api,
            writeApi,
            averageCpu,
            peakCpu,
            averageMemory,
            peakMemory,
            averageSystemCpu,
            peakSystemCpu,
            averageSystemMemory);
    }
}
