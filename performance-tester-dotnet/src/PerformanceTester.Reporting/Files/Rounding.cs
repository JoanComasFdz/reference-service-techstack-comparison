namespace PerformanceTester.Reporting.Files;

/// <summary>
/// A report rounded half to even: seconds to 3 decimals, rates, CPU and
/// memory to 2, percentages of requests to 1. The summary was rounded where it was computed, at the end of the test. Built with <c>with</c>, so every field the rounding doesn't touch is
/// kept: the warmup and an API test's abort are written as they were measured.
/// </summary>
internal static class Rounding
{
    public static TestReport RoundReport(TestReport report) => report with
    {
        TotalRuntimeSeconds = Math.Round(report.TotalRuntimeSeconds, 3),
        PhaseTimestamps = RoundPhases(report.PhaseTimestamps),
        Results = Results(report.Results),
        EventsThroughputSamples = [.. report.EventsThroughputSamples.Select(RoundThroughput)],
        ApiThroughputSamples = [.. report.ApiThroughputSamples.Select(RoundThroughput)],
        WriteApiThroughputSamples = [.. report.WriteApiThroughputSamples.Select(RoundThroughput)],
        ProcessResourceSamples = [.. report.ProcessResourceSamples.Select(Process)],
        SystemResourceSamples = [.. report.SystemResourceSamples.Select(System)],
        RabbitMqResourceSamples = [.. report.RabbitMqResourceSamples.Select(RoundContainerSample)],
        PostgresResourceSamples = [.. report.PostgresResourceSamples.Select(RoundContainerSample)],
    };

    private static PhaseTimestamps RoundPhases(PhaseTimestamps phases) => phases with
    {
        Phase1Start = Math.Round(phases.Phase1Start, 3),
        Phase1End = Math.Round(phases.Phase1End, 3),
        Phase2Start = Math.Round(phases.Phase2Start, 3),
        Phase2End = Math.Round(phases.Phase2End, 3),
        Phase3Start = Math.Round(phases.Phase3Start, 3),
        Phase3End = Math.Round(phases.Phase3End, 3),
        Phase4Start = RoundedOrNull(phases.Phase4Start, 3),
        Phase4End = RoundedOrNull(phases.Phase4End, 3),
    };

    private static TestResults Results(TestResults results) => results with
    {
        Phase0Warmup = results.Phase0Warmup is { } warmup ? RoundWarmup(warmup) : null,
        Phase1Publish = results.Phase1Publish with
        {
            DurationSeconds = Math.Round(results.Phase1Publish.DurationSeconds, 3),
            ThroughputEventsPerSec = Math.Round(results.Phase1Publish.ThroughputEventsPerSec, 2),
        },
        Phase2Consume = results.Phase2Consume with
        {
            DurationSeconds = Math.Round(results.Phase2Consume.DurationSeconds, 3),
            ThroughputEventsPerSec = Math.Round(results.Phase2Consume.ThroughputEventsPerSec, 2),
            CpuSeconds = RoundedOrNull(results.Phase2Consume.CpuSeconds, 3),
        },
        Phase3Api = RoundApi(results.Phase3Api),
        Phase4WriteApi = results.Phase4WriteApi is { } writeApi ? RoundApi(writeApi) : null,
    };

    private static WarmupResults RoundWarmup(WarmupResults warmup) => warmup with
    {
        EventsSeconds = Math.Round(warmup.EventsSeconds, 3),
        ApiSeconds = Math.Round(warmup.ApiSeconds, 3),
        WriteApiSeconds = Math.Round(warmup.WriteApiSeconds, 3),
        EventsLostSeconds = RoundedOrNull(warmup.EventsLostSeconds, 3),
        EventsLostMarginSeconds = RoundedOrNull(warmup.EventsLostMarginSeconds, 3),
        EventsBatches = Batches(warmup.EventsBatches),
        ApiLostSeconds = RoundedOrNull(warmup.ApiLostSeconds, 3),
        ApiLostMarginSeconds = RoundedOrNull(warmup.ApiLostMarginSeconds, 3),
        ApiBatches = Batches(warmup.ApiBatches),
        WriteApiLostSeconds = RoundedOrNull(warmup.WriteApiLostSeconds, 3),
        WriteApiLostMarginSeconds = RoundedOrNull(warmup.WriteApiLostMarginSeconds, 3),
        WriteApiBatches = Batches(warmup.WriteApiBatches),
    };

    private static IReadOnlyList<WarmupBatchResult>? Batches(IReadOnlyList<WarmupBatchResult>? batches)
    {
        return batches?.Select(batch => batch with { Seconds = Math.Round(batch.Seconds, 4) }).ToList();
    }

    private static ApiResults RoundApi(ApiResults api) => api with
    {
        DurationSeconds = Math.Round(api.DurationSeconds, 3),
        ThroughputCallsPerSec = Math.Round(api.ThroughputCallsPerSec, 2),
        SuccessPercentage = Math.Round(api.SuccessPercentage, 1),
        ErrorPercentage = Math.Round(api.ErrorPercentage, 1),
        AvgResponseTimeMs = RoundedOrNull(api.AvgResponseTimeMs, 3),
        P95ResponseTimeMs = RoundedOrNull(api.P95ResponseTimeMs, 3),
        P99ResponseTimeMs = RoundedOrNull(api.P99ResponseTimeMs, 3),
        P95MarginMs = RoundedOrNull(api.P95MarginMs, 3),
        P99MarginMs = RoundedOrNull(api.P99MarginMs, 3),
        CpuSeconds = RoundedOrNull(api.CpuSeconds, 3),
    };

    private static ThroughputMetricSample RoundThroughput(ThroughputMetricSample sample) => sample with
    {
        ElapsedSeconds = Math.Round(sample.ElapsedSeconds, 3),
        Rate = Math.Round(sample.Rate, 2),
    };

    private static ProcessResourceSample Process(ProcessResourceSample sample) => sample with
    {
        ElapsedSeconds = Math.Round(sample.ElapsedSeconds, 3),
        CpuPercent = Math.Round(sample.CpuPercent, 2),
        MemoryRssMb = Math.Round(sample.MemoryRssMb, 2),
    };

    private static SystemResourceSample System(SystemResourceSample sample) => sample with
    {
        ElapsedSeconds = Math.Round(sample.ElapsedSeconds, 3),
        CpuPercent = Math.Round(sample.CpuPercent, 2),
        MemoryUsedMb = Math.Round(sample.MemoryUsedMb, 2),
        MemoryTotalMb = Math.Round(sample.MemoryTotalMb, 2),
        MemoryPercent = Math.Round(sample.MemoryPercent, 2),
    };

    private static ContainerResourceSample RoundContainerSample(ContainerResourceSample sample) => sample with
    {
        ElapsedSeconds = Math.Round(sample.ElapsedSeconds, 3),
        CpuPercent = Math.Round(sample.CpuPercent, 2),
        MemoryMb = Math.Round(sample.MemoryMb, 2),
    };

    private static double? RoundedOrNull(double? value, int decimals) => value is { } known ? Math.Round(known, decimals) : null;
}
