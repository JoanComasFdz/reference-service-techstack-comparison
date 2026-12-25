using PerformanceTester.Functional;

namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// What the comparison ranks for one run, as its report stores it (<see cref="RunSummary"/>): its report, the
/// summaries of its throughput, and the averages and peaks of the service's and the machine's resources (none when not
/// measured). The service's CPU is also given per phase, and as the CPU time it spent per event, per read call and per
/// write call (none when there is nothing to divide by, or no write test). Each throughput's ramp says whether the service was still warming up during
/// that phase (<see cref="ThroughputSummary.RampPercent"/>). <see cref="Margins"/> says how far each ranked average
/// could be off.
/// </summary>
/// <remarks>
/// A run whose read or write API test was aborted (<see cref="WasAborted"/>) is shown but not ranked: its numbers are
/// partial. Nor is a run whose read or write API test failed more than <see cref="MaxErrorPercent"/> of its requests
/// (<see cref="HasTooManyErrors"/>): a failing service isn't a fast one. Nor is a run whose service didn't store the
/// work it answered for (<see cref="HasStorageMismatch"/>), one whose monitors didn't sample the whole measured window
/// (<see cref="HasIncompleteMonitoring"/>), or one measured with other settings, on another machine or
/// by another tester than the others (<see cref="IsComparable"/>, set by <see cref="Comparability.Mark"/>). See
/// <see cref="IsRanked"/>.
/// </remarks>
internal sealed record RunMetrics(
    TestReport Report,
    ThroughputSummary Events,
    ThroughputSummary Api,
    ThroughputSummary WriteApi,
    Option<double> AverageCpu,
    Option<double> PeakCpu,
    Option<double> AverageMemory,
    Option<double> PeakMemory,
    Option<double> AverageSystemCpu,
    Option<double> PeakSystemCpu,
    Option<double> AverageSystemMemory,
    Option<double> EventsCpu,
    Option<double> ApiCpu,
    Option<double> CpuMsPerEvent,
    Option<double> CpuMsPerCall,
    Option<double> WriteApiCpu,
    Option<double> CpuMsPerWrite,
    Option<double> EventsRamp,
    Option<double> ApiRamp,
    Option<double> WriteApiRamp,
    RunMargins Margins)
{
    /// <summary>
    /// The most failed requests, as a percentage of an API test's requests, that a ranked run may have. Load-testing
    /// practice tolerates about this many; above it, the service is failing rather than slow.
    /// </summary>
    public const double MaxErrorPercent = 0.1;

    /// <summary>
    /// The margin given to a run's memory, as a share of it. Memory is a level, not a noisy average, so its samples give
    /// no interval; but it moves from one run to the next: five identical runs of Go, Rust and .NET (21 Dec 2026)
    /// spread by up to 3.7 % in peak and 2.5 % in average memory. ±3 % for each run, combined for two as √2 × 3 ≈ 4.2 %,
    /// lets runs that close share a medal.
    /// </summary>
    public const double MemoryMarginShare = 0.03;

    /// <summary>The margin of <see cref="AverageMemory"/>, <see cref="MemoryMarginShare"/> of it.</summary>
    public Option<double> AverageMemoryMargin => AverageMemory.Select(memory => memory * MemoryMarginShare);

    /// <summary>The margin of <see cref="PeakMemory"/>, <see cref="MemoryMarginShare"/> of it.</summary>
    public Option<double> PeakMemoryMargin => PeakMemory.Select(memory => memory * MemoryMarginShare);

    /// <summary>
    /// How long the warmup took to reach a steady rate, its events, read calls and write calls together; none in a
    /// report from before the warmup was recorded.
    /// </summary>
    public Option<double> WarmupSeconds
    {
        get
        {
            return Report.Results.Phase0Warmup is { } warmup
                ? warmup.EventsSeconds + warmup.ApiSeconds + warmup.WriteApiSeconds
                : new Option<double>.None();
        }
    }

    /// <summary>
    /// The seconds the warmup lost because the service wasn't yet at full speed, its events, read calls and write calls
    /// together (<see cref="WarmupResults"/>); none when a part's time lost wasn't recorded.
    /// </summary>
    public Option<double> WarmupLostSeconds
    {
        get
        {
            return Report.Results.Phase0Warmup is { EventsLostSeconds: { } events, ApiLostSeconds: { } api, WriteApiLostSeconds: { } write }
                ? events + api + write
                : new Option<double>.None();
        }
    }

    /// <summary>
    /// The 95 % margin of <see cref="WarmupLostSeconds"/>: the parts' margins combined, √(a² + b² + c²); 0 when not
    /// recorded.
    /// </summary>
    public double WarmupLostMarginSeconds
    {
        get
        {
            return Report.Results.Phase0Warmup is { EventsLostMarginSeconds: { } events, ApiLostMarginSeconds: { } api, WriteApiLostMarginSeconds: { } write }
                ? Math.Sqrt((events * events) + (api * api) + (write * write))
                : 0;
        }
    }

    /// <summary>
    /// Whether <see cref="WarmupLostSeconds"/> can be ranked: recorded, every part steady, and no part's time lost
    /// below zero beyond its margin. A part that stopped at its limit before it was steady never reached full speed,
    /// so its time lost is only a lower bound; and a part whose last batches were slower than its first (its table
    /// grew, say) has a full speed that isn't one, so its time lost goes negative. Either would win the medal for the
    /// wrong reason. The value is still shown.
    /// </summary>
    public bool IsWarmupLostRanked
    {
        get
        {
            return Report.Results.Phase0Warmup is
            {
                EventsSteady: true,
                ApiSteady: true,
                WriteApiSteady: true,
                EventsLostSeconds: { } events,
                ApiLostSeconds: { } api,
                WriteApiLostSeconds: { } write,
            } warmup
                && !IsBelowZero(events, warmup.EventsLostMarginSeconds)
                && !IsBelowZero(api, warmup.ApiLostMarginSeconds)
                && !IsBelowZero(write, warmup.WriteApiLostMarginSeconds);
        }
    }

    /// <summary>Whether the run's read or write API test was aborted, so its numbers are partial.</summary>
    public bool WasAborted
    {
        get
        {
            return Report.Results.Phase3Api.WasAborted || Report.Results.Phase4WriteApi?.WasAborted == true;
        }
    }

    /// <summary>
    /// Whether the run's read or write API test failed more than <see cref="MaxErrorPercent"/> of its requests.
    /// </summary>
    public bool HasTooManyErrors
    {
        get
        {
            return CalculateErrorPercent(Report.Results.Phase3Api) > MaxErrorPercent
                || (Report.Results.Phase4WriteApi is { } write && CalculateErrorPercent(write) > MaxErrorPercent);
        }
    }

    /// <summary>
    /// What differs between this run and the reference group of runs (<see cref="Comparability"/>), one
    /// "events 100 (the others 10000)" each; empty when it is in the group, or has not been compared yet.
    /// </summary>
    public IReadOnlyList<string> Differences { get; init; } = [];

    /// <summary>Whether the run shares the reference group's settings, machine and tester.</summary>
    public bool IsComparable => Differences.Count == 0;

    /// <summary>What the service didn't store of the work it answered for (<see cref="StoredWork"/>); empty when it did.</summary>
    public IReadOnlyList<string> StorageMismatches => StoredWork.FindMismatches(Report);

    /// <summary>Whether the service's stored rows don't match the events it answered or the writes it confirmed.</summary>
    public bool HasStorageMismatch => StorageMismatches.Count > 0;

    /// <summary>What the service or system monitor missed of the measured window (<see cref="MonitorGaps"/>); empty when nothing.</summary>
    public IReadOnlyList<string> MonitoringGaps => MonitorGaps.DescribeIncomplete(Report);

    /// <summary>Whether the service or system monitor stopped early or left part of the measured window without a sample.</summary>
    public bool HasIncompleteMonitoring => MonitoringGaps.Count > 0;

    /// <summary>
    /// Whether the run takes part in the medals, podiums and highlights: not aborted, not failing too many requests,
    /// its work stored, fully monitored, and comparable with the other runs. It is shown either way.
    /// </summary>
    public bool IsRanked => !WasAborted && !HasTooManyErrors && !HasStorageMismatch && !HasIncompleteMonitoring && IsComparable;

    /// <summary>
    /// The read API test's failed requests as a percentage of its requests, from the counts: the report's
    /// <see cref="ApiResults.ErrorPercentage"/> is rounded to one decimal, too coarse for <see cref="MaxErrorPercent"/>.
    /// </summary>
    public double ApiErrorPercent => CalculateErrorPercent(Report.Results.Phase3Api);

    /// <summary>The write API test's failed requests as a percentage of its requests; none without a write test.</summary>
    public Option<double> WriteApiErrorPercent
    {
        get
        {
            return Report.Results.Phase4WriteApi is { } write ? CalculateErrorPercent(write) : new Option<double>.None();
        }
    }

    /// <summary>Whether <paramref name="lost"/> is below zero by more than its <paramref name="margin"/>.</summary>
    private static bool IsBelowZero(double lost, double? margin) => lost + (margin ?? 0) < 0;

    /// <summary>The failed requests as a percentage of the requests; zero with no request.</summary>
    public static double CalculateErrorPercent(ApiResults api)
    {
        return api.TotalRequests > 0 ? api.ErrorCount * 100.0 / api.TotalRequests : 0;
    }
}
