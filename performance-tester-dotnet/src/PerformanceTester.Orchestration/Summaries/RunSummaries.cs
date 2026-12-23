using PerformanceTester.Reporting;

namespace PerformanceTester.Orchestration.Summaries;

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
    public static RunSummary Of(TestReport report)
    {
        var eventsAverage = Throughputs.Events(report);
        var events = Throughput(report.EventsThroughputSamples, eventsAverage);
        var apiAverage = Throughputs.Api(report);
        var api = Throughput(report.ApiThroughputSamples, apiAverage);
        var writeApiAverage = Throughputs.WriteApi(report);
        var writeApi = Throughput(report.WriteApiThroughputSamples, writeApiAverage);
        var successfulRequests = report.Results.Phase3Api.SuccessCount;
        var successfulRequestsScaled = Scaled(api.Margin, api.AvgRate, successfulRequests);
        var successfulRequestsMargin = Rounded(successfulRequestsScaled, 2);
        var writeApiSuccessfulRequests = report.Results.Phase4WriteApi?.SuccessCount ?? 0;
        var writeApiSuccessfulRequestsScaled = Scaled(writeApi.Margin, writeApi.AvgRate, writeApiSuccessfulRequests);
        var writeApiSuccessfulRequestsMargin = Rounded(writeApiSuccessfulRequestsScaled, 2);
        var cpu = Cpu(report);
        var serviceSamples = MeasuredWindow.Samples(report, report.ProcessResourceSamples, sample => sample.ElapsedSeconds);
        var service = Use(serviceSamples, sample => sample.CpuPercent, sample => sample.MemoryRssMb);
        var systemSamples = MeasuredWindow.Samples(report, report.SystemResourceSamples, sample => sample.ElapsedSeconds);
        var system = Use(systemSamples, sample => sample.CpuPercent, sample => sample.MemoryUsedMb);
        var rabbitMqSamples = MeasuredWindow.Samples(report, report.RabbitMqResourceSamples, sample => sample.ElapsedSeconds);
        var rabbitMq = Use(rabbitMqSamples, sample => sample.CpuPercent, sample => sample.MemoryMb);
        var postgresSamples = MeasuredWindow.Samples(report, report.PostgresResourceSamples, sample => sample.ElapsedSeconds);
        var postgres = Use(postgresSamples, sample => sample.CpuPercent, sample => sample.MemoryMb);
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
    private static ThroughputSummary Throughput(IReadOnlyList<ThroughputMetricSample> samples, ThroughputSummary summary)
    {
        var rates = samples.Select(sample => sample.Rate).ToList();
        var margin = MeanMargin.Of(rates);
        var ramp = Ramp.Percent(rates);
        var roundedMargin = Rounded(margin, 2);
        var roundedRamp = Math.Round(ramp, 1);
        return summary with { Margin = roundedMargin, RampPercent = double.IsNaN(ramp) ? null : roundedRamp };
    }

    /// <summary>
    /// The CPU per phase and per unit of work, from the CPU time the service used in the event test and the read API
    /// test. The margins take the relative margin of the mean of the CPU samples taken in each phase: the CPU time is
    /// exact, the margin says how much the service's CPU moved inside the phase.
    /// </summary>
    private static CpuPerWork Cpu(TestReport report)
    {
        var phases = report.PhaseTimestamps;
        var eventsSeconds = phases.Phase2End - phases.Phase2Start;
        var apiSeconds = phases.Phase3End - phases.Phase3Start;
        var eventsCpuSeconds = report.Results.Phase2Consume.CpuSeconds;
        var apiCpuSeconds = report.Results.Phase3Api.CpuSeconds;
        var msPerEvent = MsPer(eventsCpuSeconds, report.Configuration.NumEvents);
        var msPerCall = MsPer(apiCpuSeconds, report.Results.Phase3Api.SuccessCount);
        var eventsMargin = RelativeMargin(report, phases.Phase2Start, phases.Phase2End);
        var apiMargin = RelativeMargin(report, phases.Phase3Start, phases.Phase3End);
        var msPerEventMargin = eventsMargin * msPerEvent;
        var msPerCallMargin = apiMargin * msPerCall;
        return new CpuPerWork
        {
            EventsPercent = PercentOf(eventsCpuSeconds, eventsSeconds),
            ApiPercent = PercentOf(apiCpuSeconds, apiSeconds),
            MsPerEvent = Rounded(msPerEvent, 4),
            MsPerEventMargin = Rounded(msPerEventMargin, 4),
            MsPerCall = Rounded(msPerCall, 4),
            MsPerCallMargin = Rounded(msPerCallMargin, 4),
        };
    }

    /// <summary>
    /// The margin of the mean of the service's CPU samples taken from <paramref name="start"/> to
    /// <paramref name="end"/> whose interval lies inside too (<see cref="MeasuredWindow.Inside"/>), as a share of that
    /// mean; null when it can't be estimated.
    /// </summary>
    private static double? RelativeMargin(TestReport report, double start, double end)
    {
        (double Start, double End)[] phase = [(start, end)];
        var samples = MeasuredWindow.Inside(report.ProcessResourceSamples, sample => sample.ElapsedSeconds, phase)
            .Select(sample => sample.CpuPercent)
            .ToList();
        var margin = MeanMargin.Of(samples);
        var mean = SampleStatistics.CalculateAverage(samples);
        return Scaled(margin, mean, 1);
    }

    /// <summary>
    /// <paramref name="margin"/> of <paramref name="value"/>, as the same share of <paramref name="derived"/>, a value
    /// computed in proportion to it; null when the margin is unknown, 0 when the value is zero or not measured.
    /// </summary>
    private static double? Scaled(double? margin, double value, double derived)
    {
        if (margin is not { } known)
        {
            return null;
        }

        var scaled = known / value * derived;
        return double.IsFinite(scaled) ? Math.Abs(scaled) : 0;
    }

    /// <summary>The CPU time per unit of work, in milliseconds; null without a CPU time or a unit.</summary>
    private static double? MsPer(double? cpuSeconds, int units) =>
        cpuSeconds is { } seconds && units > 0 ? seconds * 1000 / units : null;

    /// <summary>
    /// The CPU time over the phase's duration, in percent (100 % is one core), rounded to 2 decimals; null without
    /// either.
    /// </summary>
    private static double? PercentOf(double? cpuSeconds, double phaseSeconds) =>
        cpuSeconds is { } seconds && phaseSeconds > 0 ? Math.Round(seconds / phaseSeconds * 100, 2) : null;

    private static double? Rounded(double? value, int decimals) => value is { } known ? Math.Round(known, decimals) : null;

    /// <summary>The CPU and memory of <paramref name="samples"/>; each null without a sample.</summary>
    private static ResourceUse Use<T>(IReadOnlyList<T> samples, Func<T, double> cpu, Func<T, double> memory)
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
