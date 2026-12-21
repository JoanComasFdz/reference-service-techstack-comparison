using PerformanceTester.Reporting.Summaries;

namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// Measures a run for the comparison, from its report's samples.
/// </summary>
internal static class Metrics
{
    /// <summary>
    /// The throughput summaries (rounded as in the report's files) and the averages and peaks of the service's CPU and
    /// memory and of the machine's CPU and memory (not rounded), over the measured window (<see cref="MeasuredWindow"/>), and how far each ranked average could be off
    /// (<see cref="RunMargins"/>).
    /// </summary>
    public static RunMetrics Measure(TestReport report)
    {
        var events = SampleStatistics.CalculateThroughputSummary(report.EventsThroughputSamples);
        var api = SampleStatistics.CalculateThroughputSummary(report.ApiThroughputSamples);
        var writeApi = SampleStatistics.CalculateThroughputSummary(report.WriteApiThroughputSamples);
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
        var eventsCpuSamples = PhaseCpu(report, phases.Phase2Start, phases.Phase2End);
        var apiCpuSamples = PhaseCpu(report, phases.Phase3Start, phases.Phase3End);
        var eventsCpu = SampleStatistics.CalculateAverage(eventsCpuSamples);
        var apiCpu = SampleStatistics.CalculateAverage(apiCpuSamples);
        var cpuMsPerEvent = CpuMsPer(eventsCpu, phases.Phase2End - phases.Phase2Start, report.Configuration.NumEvents);
        var cpuMsPerCall = CpuMsPer(apiCpu, phases.Phase3End - phases.Phase3Start, report.Results.Phase3Api.TotalRequests);
        var eventRates = report.EventsThroughputSamples.Select(sample => sample.Rate);
        var apiRates = report.ApiThroughputSamples.Select(sample => sample.Rate);
        var writeApiRates = report.WriteApiThroughputSamples.Select(sample => sample.Rate);
        var eventsRamp = Ramp.Percent(eventRates);
        var apiRamp = Ramp.Percent(apiRates);
        var writeApiRamp = Ramp.Percent(writeApiRates);
        var eventsRateMargin = RateMargin(report.EventsThroughputSamples);
        var apiRateMargin = RateMargin(report.ApiThroughputSamples);
        var writeApiRateMargin = RateMargin(report.WriteApiThroughputSamples);
        var successfulRequests = report.Results.Phase3Api.SuccessCount;
        var eventsCpuMargin = MeanMargin.Of(eventsCpuSamples);
        var apiCpuMargin = MeanMargin.Of(apiCpuSamples);
        var successfulRequestsMargin = Scaled(apiRateMargin, api.AvgRate, successfulRequests);
        var writeApiSuccessfulRequests = report.Results.Phase4WriteApi?.SuccessCount ?? 0;
        var writeApiSuccessfulRequestsMargin = Scaled(writeApiRateMargin, writeApi.AvgRate, writeApiSuccessfulRequests);
        var cpuSegments = PhaseSegments(report, process);
        var averageCpuMargin = MeanMargin.OfSegments(cpuSegments);
        var cpuMsPerEventMargin = Scaled(eventsCpuMargin, eventsCpu, cpuMsPerEvent);
        var cpuMsPerCallMargin = Scaled(apiCpuMargin, apiCpu, cpuMsPerCall);
        var margins = new RunMargins(
            eventsRateMargin,
            apiRateMargin,
            writeApiRateMargin,
            successfulRequestsMargin,
            writeApiSuccessfulRequestsMargin,
            averageCpuMargin,
            eventsCpuMargin,
            apiCpuMargin,
            cpuMsPerEventMargin,
            cpuMsPerCallMargin);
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
            writeApiRamp,
            margins);
    }

    /// <summary>The service's CPU in the samples taken from <paramref name="start"/> to <paramref name="end"/> (elapsed seconds).</summary>
    private static IReadOnlyList<double> PhaseCpu(TestReport report, double start, double end) =>
        report.ProcessResourceSamples
            .Where(sample => sample.ElapsedSeconds >= start && sample.ElapsedSeconds <= end)
            .Select(sample => sample.CpuPercent)
            .ToList();

    /// <summary>
    /// The CPU of <paramref name="samples"/> split where a phase starts or ends, so each part has one level of load.
    /// </summary>
    private static IReadOnlyList<IReadOnlyList<double>> PhaseSegments(TestReport report, IReadOnlyList<ProcessResourceSample> samples)
    {
        var phases = report.PhaseTimestamps;
        double?[] marks = [phases.Phase1End, phases.Phase2Start, phases.Phase2End, phases.Phase3Start, phases.Phase3End, phases.Phase4Start];
        var boundaries = marks.OfType<double>().Distinct().Order().ToList();
        return samples
            .GroupBy(sample => boundaries.Count(boundary => sample.ElapsedSeconds >= boundary))
            .Select(segment => (IReadOnlyList<double>)segment.Select(sample => sample.CpuPercent).ToList())
            .ToList();
    }

    /// <summary>The margin of a throughput's average, from the rates of its samples.</summary>
    private static double RateMargin(IReadOnlyList<ThroughputMetricSample> samples)
    {
        var rates = samples.Select(sample => sample.Rate).ToList();
        return MeanMargin.Of(rates);
    }

    /// <summary>
    /// <paramref name="margin"/> of <paramref name="value"/>, as the same share of <paramref name="derived"/>, a value
    /// computed in proportion to it; 0 when either is zero or not measured.
    /// </summary>
    private static double Scaled(double margin, double value, double derived)
    {
        var scaled = margin / value * derived;
        return double.IsFinite(scaled) ? Math.Abs(scaled) : 0;
    }

    /// <summary>
    /// The CPU time per unit of work, in milliseconds: <paramref name="cpuPercent"/> (100 % is one core) over
    /// <paramref name="seconds"/>, divided by <paramref name="units"/>. NaN when there is no unit or no time.
    /// </summary>
    private static double CpuMsPer(double cpuPercent, double seconds, int units) =>
        units > 0 && seconds > 0 ? cpuPercent / 100 * seconds * 1000 / units : double.NaN;
}
