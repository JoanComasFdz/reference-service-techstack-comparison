using PerformanceTester.Reporting.Summaries;

namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// Measures a run for the comparison, from its report's samples.
/// </summary>
internal static class Metrics
{
    /// <summary>
    /// The throughput summaries (rounded as in the report's files) and the averages and peaks of the service's CPU and
    /// memory and of the machine's CPU and memory (not rounded), over the measured window (<see cref="MeasuredWindow"/>).
    /// </summary>
    public static RunMetrics Measure(TestReport report)
    {
        var events = SampleStatistics.CalculateThroughputSummary(report.EventsThroughputSamples, sample => sample.Rate, sample => sample.CumulativeCount);
        var api = SampleStatistics.CalculateThroughputSummary(report.ApiThroughputSamples, sample => sample.Rate, sample => sample.CumulativeCount);
        var writeApi = SampleStatistics.CalculateThroughputSummary(report.WriteApiThroughputSamples, sample => sample.Rate, sample => sample.CumulativeCount);
        var process = MeasuredWindow.Samples(report, report.ProcessResourceSamples, sample => sample.ElapsedSeconds);
        var system = MeasuredWindow.Samples(report, report.SystemResourceSamples, sample => sample.ElapsedSeconds);
        var cpu = process.Select(sample => sample.CpuPercent).ToList();
        var memory = process.Select(sample => sample.MemoryRssMb).ToList();
        var systemCpu = system.Select(sample => sample.CpuPercent).ToList();
        var systemMemory = system.Select(sample => sample.MemoryUsedMb).ToList();
        var averageCpu = SampleStatistics.CalculateAverage(cpu);
        var peakCpu = SampleStatistics.CalculateMax(cpu);
        var averageMemory = SampleStatistics.CalculateAverage(memory);
        var peakMemory = SampleStatistics.CalculateMax(memory);
        var averageSystemCpu = SampleStatistics.CalculateAverage(systemCpu);
        var peakSystemCpu = SampleStatistics.CalculateMax(systemCpu);
        var averageSystemMemory = SampleStatistics.CalculateAverage(systemMemory);
        var phases = report.PhaseTimestamps;
        var eventsCpu = PhaseCpu(report, phases.Phase2Start, phases.Phase2End);
        var apiCpu = PhaseCpu(report, phases.Phase3Start, phases.Phase3End);
        var cpuMsPerEvent = CpuMsPer(eventsCpu, phases.Phase2End - phases.Phase2Start, report.Configuration.NumEvents);
        var cpuMsPerCall = CpuMsPer(apiCpu, phases.Phase3End - phases.Phase3Start, report.Results.Phase3Api.TotalRequests);
        var eventRates = report.EventsThroughputSamples.Select(sample => sample.Rate);
        var apiRates = report.ApiThroughputSamples.Select(sample => sample.Rate);
        var writeApiRates = report.WriteApiThroughputSamples.Select(sample => sample.Rate);
        var eventsRamp = Ramp.Percent(eventRates);
        var apiRamp = Ramp.Percent(apiRates);
        var writeApiRamp = Ramp.Percent(writeApiRates);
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
            averageSystemMemory,
            eventsCpu,
            apiCpu,
            cpuMsPerEvent,
            cpuMsPerCall,
            eventsRamp,
            apiRamp,
            writeApiRamp);
    }

    /// <summary>The service's average CPU over the samples taken from <paramref name="start"/> to <paramref name="end"/> (elapsed seconds); NaN without one.</summary>
    private static double PhaseCpu(TestReport report, double start, double end)
    {
        var cpu = report.ProcessResourceSamples
            .Where(sample => sample.ElapsedSeconds >= start && sample.ElapsedSeconds <= end)
            .Select(sample => sample.CpuPercent)
            .ToList();
        return cpu.Count == 0 ? double.NaN : cpu.Average();
    }

    /// <summary>
    /// The CPU time per unit of work, in milliseconds: <paramref name="cpuPercent"/> (100 % is one core) over
    /// <paramref name="seconds"/>, divided by <paramref name="units"/>. NaN when there is no unit or no time.
    /// </summary>
    private static double CpuMsPer(double cpuPercent, double seconds, int units) =>
        units > 0 && seconds > 0 ? cpuPercent / 100 * seconds * 1000 / units : double.NaN;
}
