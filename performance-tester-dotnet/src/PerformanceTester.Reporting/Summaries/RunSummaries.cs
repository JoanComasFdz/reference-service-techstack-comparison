
namespace PerformanceTester.Reporting.Summaries;

/// <summary>
/// The figures the comparison ranks and the chart shows, computed once from what the run measured, when the test ends
/// (<see cref="RunSummary"/>), and rounded half to even as the report keeps them: margins of rates and counts to 2
/// decimals, CPU percentages to 2, CPU milliseconds and their margins to 4, ramps to 1; a margin that can't be estimated
/// is null, not 0 (<see cref="MeanMargin"/>) (rates, CPU and memory are rounded
/// to 2 by <see cref="SampleStatistics"/>). The report stores them; nothing reads the samples again to rank.
/// </summary>
internal static class RunSummaries
{
    /// <summary>
    /// The summary of <paramref name="report"/>: its three throughputs (with their margins and ramps), the CPU time per
    /// phase and per unit of work, from the CPU times its results hold, and the CPU and memory of the service, the machine
    /// and both containers over the measured window (<see cref="MeasuredWindow"/>).
    /// </summary>
    public static RunSummary Summarize(TestReport report)
    {
        var eventsAverage = Throughputs.SummarizeEvents(report);
        var events = CalculateThroughput(report.EventsThroughputSamples, eventsAverage);
        var apiAverage = Throughputs.SummarizeApi(report);
        var api = CalculateThroughput(report.ApiThroughputSamples, apiAverage);
        var writeApiAverage = Throughputs.WriteApi(report);
        var writeApi = CalculateThroughput(report.WriteApiThroughputSamples, writeApiAverage);
        var successfulRequests = report.Results.Phase3Api.SuccessCount;
        var successfulRequestsScaled = ScaleMargin(api.Margin, api.AvgRate, successfulRequests);
        var successfulRequestsMargin = RoundKnown(successfulRequestsScaled, 2);
        var writeApiSuccessfulRequests = report.Results.Phase4WriteApi?.SuccessCount ?? 0;
        var writeApiSuccessfulRequestsScaled = ScaleMargin(writeApi.Margin, writeApi.AvgRate, writeApiSuccessfulRequests);
        var writeApiSuccessfulRequestsMargin = RoundKnown(writeApiSuccessfulRequestsScaled, 2);
        var cpu = CalculateCpu(report);
        var serviceSamples = MeasuredWindow.SelectInside(report, report.ProcessResourceSamples, sample => sample.ElapsedSeconds);
        var service = SummarizeUse(serviceSamples, sample => sample.CpuPercent, sample => sample.MemoryRssMb);
        var systemSamples = MeasuredWindow.SelectInside(report, report.SystemResourceSamples, sample => sample.ElapsedSeconds);
        var system = SummarizeUse(systemSamples, sample => sample.CpuPercent, sample => sample.MemoryUsedMb);
        var rabbitMqSamples = MeasuredWindow.SelectInside(report, report.RabbitMqResourceSamples, sample => sample.ElapsedSeconds);
        var rabbitMq = SummarizeUse(rabbitMqSamples, sample => sample.CpuPercent, sample => sample.MemoryMb);
        var postgresSamples = MeasuredWindow.SelectInside(report, report.PostgresResourceSamples, sample => sample.ElapsedSeconds);
        var postgres = SummarizeUse(postgresSamples, sample => sample.CpuPercent, sample => sample.MemoryMb);
        return new RunSummary
        {
            Events = events,
            Api = api,
            WriteApi = writeApi,
            SuccessfulRequestsMargin = successfulRequestsMargin,
            WriteApiSuccessfulRequestsMargin = writeApiSuccessfulRequestsMargin,
            Cpu = cpu,
            Service = service,
            System = system,
            RabbitMq = rabbitMq,
            Postgres = postgres,
        };
    }

    /// <summary><paramref name="summary"/> with the margin of its average and its ramp, from its samples' rates.</summary>
    private static ThroughputSummary CalculateThroughput(IReadOnlyList<ThroughputMetricSample> samples, ThroughputSummary summary)
    {
        var rates = samples.Select(sample => sample.Rate).ToList();
        var margin = MeanMargin.Calculate(rates);
        var ramp = Ramp.CalculatePercent(rates);
        var roundedMargin = RoundKnown(margin, 2);
        var roundedRamp = RoundKnown(ramp, 1);
        return summary with { Margin = roundedMargin, RampPercent = roundedRamp };
    }

    /// <summary>
    /// The CPU per phase and per unit of work, from the CPU time the service used in the event test, the read API test
    /// and the write API test (when the run has one). The margins take the relative margin of the mean of the CPU samples taken in each phase: the CPU time is
    /// exact, the margin says how much the service's CPU moved inside the phase. Each margin also adds the clock's
    /// step (<see cref="CalculateTickMarginMs"/>).
    /// </summary>
    private static CpuPerWork CalculateCpu(TestReport report)
    {
        var phases = report.PhaseTimestamps;
        var eventsSeconds = phases.Phase2End - phases.Phase2Start;
        var apiSeconds = phases.Phase3End - phases.Phase3Start;
        var eventsCpuSeconds = report.Results.Phase2Consume.CpuSeconds;
        var apiCpuSeconds = report.Results.Phase3Api.CpuSeconds;
        var msPerEvent = CalculateMsPer(eventsCpuSeconds, report.Configuration.NumEvents);
        var msPerCall = CalculateMsPer(apiCpuSeconds, report.Results.Phase3Api.SuccessCount);
        var eventsMargin = CalculateRelativeMargin(report, phases.Phase2Start, phases.Phase2End);
        var apiMargin = CalculateRelativeMargin(report, phases.Phase3Start, phases.Phase3End);
        var eventsTicks = CalculateTickMarginMs(report, report.Configuration.NumEvents);
        var apiTicks = CalculateTickMarginMs(report, report.Results.Phase3Api.SuccessCount);
        var msPerEventMargin = eventsMargin * msPerEvent + eventsTicks;
        var msPerCallMargin = apiMargin * msPerCall + apiTicks;
        var write = WriteCpu(report);
        return new CpuPerWork
        {
            EventsPercent = CalculatePercent(eventsCpuSeconds, eventsSeconds),
            ApiPercent = CalculatePercent(apiCpuSeconds, apiSeconds),
            MsPerEvent = RoundKnown(msPerEvent, 4),
            MsPerEventMargin = RoundKnown(msPerEventMargin, 4),
            MsPerCall = RoundKnown(msPerCall, 4),
            MsPerCallMargin = RoundKnown(msPerCallMargin, 4),
            WriteApiPercent = write.Percent,
            MsPerWrite = write.MsPer,
            MsPerWriteMargin = write.MsPerMargin,
        };
    }

    /// <summary>
    /// The write API test's CPU, computed as the read API test's: over its duration, and per successful request with
    /// its margin, rounded the same way; all null in a run without a write test.
    /// </summary>
    private static (double? Percent, double? MsPer, double? MsPerMargin) WriteCpu(TestReport report)
    {
        var phases = report.PhaseTimestamps;
        if (report.Results.Phase4WriteApi is not { } writeApi || phases is not { Phase4Start: { } start, Phase4End: { } end })
        {
            return (null, null, null);
        }

        var msPerWrite = CalculateMsPer(writeApi.CpuSeconds, writeApi.SuccessCount);
        var margin = CalculateRelativeMargin(report, start, end);
        var ticks = CalculateTickMarginMs(report, writeApi.SuccessCount);
        var msPerWriteMargin = margin * msPerWrite + ticks;
        var percent = CalculatePercent(writeApi.CpuSeconds, end - start);
        var roundedMsPerWrite = RoundKnown(msPerWrite, 4);
        var roundedMargin = RoundKnown(msPerWriteMargin, 4);
        return (percent, roundedMsPerWrite, roundedMargin);
    }

    /// <summary>
    /// How far the CPU time per unit can be off because the operating system counts CPU time in steps
    /// (<see cref="MonitoredProcess.CpuTimeResolutionMs"/>): a phase's CPU time is the difference of two reads, each up
    /// to one step behind, so up to two steps over <paramref name="units"/>, in milliseconds. It is a bound, not noise,
    /// so it is added to the noise margin rather than combined with it. 0 without a step or a unit.
    /// </summary>
    private static double CalculateTickMarginMs(TestReport report, int units)
    {
        return report.MonitoredProcess.CpuTimeResolutionMs is { } step && units > 0 ? 2 * step / units : 0;
    }

    /// <summary>
    /// The margin of the mean of the service's CPU samples taken from <paramref name="start"/> to
    /// <paramref name="end"/> whose interval lies inside too (<see cref="MeasuredWindow.SelectInside"/>), as a share of that
    /// mean; null when it can't be estimated.
    /// </summary>
    private static double? CalculateRelativeMargin(TestReport report, double start, double end)
    {
        (double Start, double End)[] phase = [(start, end)];
        var samples = MeasuredWindow.SelectInside(report.ProcessResourceSamples, sample => sample.ElapsedSeconds, phase)
            .Select(sample => sample.CpuPercent)
            .ToList();
        var margin = MeanMargin.Calculate(samples);
        var mean = SampleStatistics.CalculateAverage(samples);
        return ScaleMargin(margin, mean, 1);
    }

    /// <summary>
    /// <paramref name="margin"/> of <paramref name="value"/>, as the same share of <paramref name="derived"/>, a value
    /// computed in proportion to it; null when the margin is unknown, 0 when the value is zero or not measured.
    /// </summary>
    private static double? ScaleMargin(double? margin, double? value, double derived)
    {
        if (margin is not { } known)
        {
            return null;
        }

        if (value is not { } measured)
        {
            return 0;
        }

        var scaled = known / measured * derived;
        return double.IsFinite(scaled) ? Math.Abs(scaled) : 0;
    }

    /// <summary>The CPU time per unit of work, in milliseconds; null without a CPU time or a unit.</summary>
    private static double? CalculateMsPer(double? cpuSeconds, int units)
    {
        return cpuSeconds is { } seconds && units > 0 ? seconds * 1000 / units : null;
    }

    /// <summary>
    /// The CPU time over the phase's duration, in percent (100 % is one core), rounded to 2 decimals; null without
    /// either.
    /// </summary>
    private static double? CalculatePercent(double? cpuSeconds, double phaseSeconds)
    {
        return cpuSeconds is { } seconds && phaseSeconds > 0 ? Math.Round(seconds / phaseSeconds * 100, 2) : null;
    }

    private static double? RoundKnown(double? value, int decimals) => value is { } known ? Math.Round(known, decimals) : null;

    /// <summary>The CPU and memory of <paramref name="samples"/>; each null without a sample.</summary>
    private static ResourceUse SummarizeUse<T>(IReadOnlyList<T> samples, Func<T, double> cpu, Func<T, double> memory)
    {
        if (samples.Count == 0)
        {
            return new ResourceUse();
        }

        var cpuValues = samples.Select(cpu).ToList();
        var memoryValues = samples.Select(memory).ToList();
        var cpuSummary = SampleStatistics.CalculateResourceSummary(cpuValues, "%");
        var memorySummary = SampleStatistics.CalculateResourceSummary(memoryValues, "MiB");
        return new ResourceUse { Cpu = cpuSummary, Memory = memorySummary };
    }
}
