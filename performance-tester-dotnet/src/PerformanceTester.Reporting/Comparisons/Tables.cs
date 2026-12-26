using PerformanceTester.Functional;
using PerformanceTester.Reporting.Summaries;

namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// The comparison's eight tables (and <see cref="AtAGlance"/>, built from the runs): which columns each one shows, which of them are ranked and which way, and how its
/// rows are sorted. <see cref="MarkdownTable"/> writes them.
/// </summary>
internal static class Tables
{
    /// <summary>
    /// The service, marked "(aborted)" when its read or write API test was cut short, "(errors)" when it failed too
    /// many requests (<see cref="RunMetrics.HasTooManyErrors"/>), "(not stored)" when its stored rows don't match its
    /// work (<see cref="RunMetrics.HasStorageMismatch"/>), "(incomplete monitoring)" when the service or system monitor didn't sample the whole
    /// measured window (<see cref="RunMetrics.HasIncompleteMonitoring"/>), or "(other settings)" when it isn't comparable with the
    /// other runs (<see cref="RunMetrics.IsComparable"/>).
    /// </summary>
    public static readonly Column Process = new Column.Plain("Process", FormatProcessName);

    /// <summary>The margin of a value counted, not sampled (an error percentage), taken as exact: it shares a medal only with the same value.</summary>
    private static Option<double> TakeNoMargin(RunMetrics run) => 0.0;

    private static readonly IReadOnlyList<string> RunsNotes =
    [
        "*Runtime: not ranked. It includes the warmup, which a JIT runtime needs longer for; the warmup table ranks the time it lost before full speed.",
        "**Events Stored: the rows in the service's database after the event test, which started empty: one per event when the service stored every event it answered. N/A for reports written before they were counted.",
    ];

    // The notes the events, read API and write API tables share, and the numbers in them from the constants that decide them.

    private const string StdDevNote = "**Std Dev: Standard deviation of the throughput. Not ranked: it shows whether a service runs steadily or in bursts, and a slower service varies less.";

    private const string CvNote = "***CV%: Coefficient of variation (std dev / mean × 100), the variation relative to the average. Not ranked, for the same reason.";

    private static readonly string RampNote = string.Create(
        CultureInfo.InvariantCulture,
        $"†Ramp %: how much slower the first {Ramp.StartShare * 100:0.#} % of the samples were than the second half. Above 5 %, the service was still warming up during the measured phase, and its averages include that.");

    private static readonly IReadOnlyList<string> EventsNotes =
    [
        "Avg (events/s) is ranked; Peak and Min are not: each is one 500 ms window, a single sample with no margin, so a medal on it would rank one lucky or unlucky half-second.",
        "*Min (events/s): Lowest throughput recorded during testing (excludes zero values).",
        StdDevNote,
        CvNote,
        RampNote,
    ];

    private static readonly string ErrorsNote = string.Create(
        CultureInfo.InvariantCulture,
        $"Errors and Error %: the failed requests (an unexpected status, or no answer), and their share of all requests, which is ranked: runs of different lengths make different counts. A run with more than {RunMetrics.MaxErrorPercent:0.###} % failed requests gets no medal: the service was failing, not just slow.");

    private static readonly IReadOnlyList<string> ApiNotes =
    [
        "Avg (calls/s) is ranked; Successful Requests, Peak and Min (calls/s) and Avg Response Time are not. With one worker, each call starts when the previous one has answered, so calls per second is one second divided by the average response time, and the successful requests are that rate times the test's duration: one result, written several ways, that wins one medal. P95 and P99 are ranked: they show the slowest calls, which the average hides.",
        "*Min (calls/s): Lowest throughput recorded during testing (excludes zero values). Not ranked: P99 already shows the slow end.",
        StdDevNote,
        CvNote,
        "Successful Requests, Avg, Peak and Min (calls/s) and the response times count the successful requests only: a failed request, such as a 500 or a 404, is the cheapest answer a server can give. Reports written before this counted every request.",
        ErrorsNote,
        "****Response times as k6 measured them, per request, kept to 0.01 ms. N/A for reports written before they were recorded. P95 and P99 carry ± in ms: the 95 % interval of the percentile from the run's own requests (its order statistics), at least 0.01 ms; ±? when there were too few requests to bound it (or in a report from before it was recorded), and then it shares its place.",
        RampNote,
    ];

    private static readonly IReadOnlyList<Column> RunsColumns =
    [
        new Column.Plain("Test Date (UTC)", run => Formatting.FormatDate(run.Report.TestDate)),
        Process,
        new Column.Plain("Runtime (s)*", run => FormatTwoDecimals(run.Report.TotalRuntimeSeconds)),
        new Column.Plain("Events", run => Formatting.FormatCount(run.Report.Configuration.NumEvents)),
        new Column.Plain("Events Stored**", FormatEventsStored),
        new Column.Plain("API Duration", run => run.Report.Configuration.ApiDuration),
        new Column.Plain("Workers", run => Formatting.FormatCount(run.Report.Configuration.ApiConcurrentWorkers)),
    ];

    /// <summary>Every run, shortest first: when it ran, how long it took, and its configuration. Not ranked.</summary>
    public static readonly Table Runs = new(
        "## Test Runs Overview (sorted by Runtime - not ranked)",
        RunsColumns,
        runs => SortLowestFirst(runs, run => run.Report.TotalRuntimeSeconds),
        RunsNotes);

    private static readonly IReadOnlyList<Column> WarmupColumns =
    [
        Process,
        new Column.Ranked("Lost (s)*", run => run.WarmupLostSeconds, run => run.WarmupLostMarginSeconds, FormatTwoDecimals, Medals.PlaceLowestFirst, AbsoluteMargin: true, Ranks: run => run.IsWarmupLostRanked),
        new Column.Plain("Events Lost (s)", run => FormatTwoDecimals(run.Report.Results.Phase0Warmup?.EventsLostSeconds)),
        new Column.Plain("Read Lost (s)", run => FormatTwoDecimals(run.Report.Results.Phase0Warmup?.ApiLostSeconds)),
        new Column.Plain("Write Lost (s)", run => FormatTwoDecimals(run.Report.Results.Phase0Warmup?.WriteApiLostSeconds)),
        new Column.Plain("Ran (s)**", run => FormatTwoDecimals(run.WarmupSeconds)),
        new Column.Plain("Events***", run => FormatWarmupEvents(run.Report.Results.Phase0Warmup)),
        new Column.Plain("Read Calls***", run => FormatWarmupApiCalls(run.Report.Results.Phase0Warmup)),
        new Column.Plain("Write Calls***", run => FormatWarmupWriteApiCalls(run.Report.Results.Phase0Warmup)),
    ];

    private static readonly IReadOnlyList<string> WarmupNotes =
    [
        "*Lost (s): the seconds the warmup lost because the service wasn't yet at full speed, its events, read calls and write calls together: the time each part's batches took minus the time the same work takes at full speed (the median rate of its last 6 batches). A service at full speed from the first call loses about 0 s, however fast it is; a JIT runtime loses the time it pays before it runs at full speed, which a short burst of work pays too. ± is the 95 % margin from how much the last batches vary; runs within each other's margin share a medal. N/A for reports written before it was recorded, or when a part ran too few batches to tell.",
        "**Ran (s): how long the warmup ran, not ranked: every service runs at least 12 batches of each part before its rate can be called steady, so this is mostly that fixed work divided by the service's speed.",
        "***A count marked ! wasn't steady yet: that part reached its limit first, so full speed wasn't reached and its time lost is a lower bound.",
        "A Lost marked ! is shown but not ranked: a part wasn't steady (its time lost is a lower bound, so the service could have lost more), or a part's time lost is below zero beyond its margin (its last batches were slower than its first, so what it calls full speed isn't). Either would win the medal for the wrong reason.",
    ];

    /// <summary>
    /// How many seconds each run's warmup lost before the service ran at full speed, and how much it did, least first.
    /// Only runs whose report recorded the warmup are in it.
    /// </summary>
    public static readonly Table Warmup = new(
        "### Warmup: Time Lost Before Full Speed (sorted by Lost - lower is better)",
        WarmupColumns,
        runs => SortLowestFirst(runs, run => run.WarmupLostSeconds),
        WarmupNotes);

    private static readonly IReadOnlyList<Column> EventsColumns =
    [
        Process,
        new Column.Ranked("Avg (events/s)", run => run.Events.AvgRate, run => run.Margins.EventsRate, FormatTwoDecimals, Medals.PlaceHighestFirst),
        new Column.Plain("Peak (events/s)", run => FormatTwoDecimals(run.Events.PeakRate)),
        new Column.Plain("Min (events/s)*", run => FormatTwoDecimals(run.Events.MinRate)),
        new Column.Plain("Std Dev**", run => FormatTwoDecimals(run.Events.StdDevRate)),
        new Column.Plain("CV%***", run => FormatOneDecimal(run.Events.CvRate)),
        new Column.Plain("Ramp %†", run => FormatOneDecimal(run.EventsRamp)),
    ];

    /// <summary>The events consumed per second, highest average first.</summary>
    public static readonly Table Events = new(
        "### Event Processing Throughput (sorted by Avg - higher is better)",
        EventsColumns,
        runs => runs.OrderByDescending(run => run.Events.AvgRate),
        EventsNotes);

    private static readonly IReadOnlyList<Column> ApiColumns =
    [
        Process,
        new Column.Plain("Successful Requests", run => Formatting.FormatCount(run.Report.Results.Phase3Api.SuccessCount)),
        new Column.Plain("Errors", run => Formatting.FormatCount(run.Report.Results.Phase3Api.ErrorCount)),
        new Column.Ranked("Error %", run => run.ApiErrorPercent, TakeNoMargin, FormatTwoDecimals, Medals.PlaceLowestFirst),
        new Column.Ranked("Avg (calls/s)", run => run.Api.AvgRate, run => run.Margins.ApiRate, FormatTwoDecimals, Medals.PlaceHighestFirst),
        new Column.Plain("Peak (calls/s)", run => FormatTwoDecimals(run.Api.PeakRate)),
        new Column.Plain("Min (calls/s)*", run => FormatTwoDecimals(run.Api.MinRate)),
        new Column.Plain("Std Dev**", run => FormatTwoDecimals(run.Api.StdDevRate)),
        new Column.Plain("CV%***", run => FormatOneDecimal(run.Api.CvRate)),
        new Column.Plain("Avg Response Time (ms)****", run => FormatTwoDecimals(run.Report.Results.Phase3Api.AvgResponseTimeMs)),
        new Column.Ranked("P95 (ms)", run => run.Report.Results.Phase3Api.P95ResponseTimeMs.ToOption(), run => run.Report.Results.Phase3Api.P95MarginMs.ToOption(), FormatTwoDecimals, Medals.PlaceLowestFirst, AbsoluteMargin: true),
        new Column.Ranked("P99 (ms)", run => run.Report.Results.Phase3Api.P99ResponseTimeMs.ToOption(), run => run.Report.Results.Phase3Api.P99MarginMs.ToOption(), FormatTwoDecimals, Medals.PlaceLowestFirst, AbsoluteMargin: true),
        new Column.Plain("Ramp %†", run => FormatOneDecimal(run.ApiRamp)),
    ];

    /// <summary>The read API calls (<c>GET /kpi</c>) per second, highest average first.</summary>
    public static readonly Table Api = new(
        "### API Throughput (sorted by Avg - higher is better)",
        ApiColumns,
        runs => runs.OrderByDescending(run => run.Api.AvgRate),
        ApiNotes);

    private static readonly IReadOnlyList<Column> WriteApiColumns =
    [
        Process,
        new Column.Plain("Successful Requests", run => Formatting.FormatCount(run.Report.Results.Phase4WriteApi?.SuccessCount ?? 0)),
        new Column.Plain("Errors", run => Formatting.FormatCount(run.Report.Results.Phase4WriteApi?.ErrorCount ?? 0)),
        new Column.Ranked("Error %", run => run.WriteApiErrorPercent, TakeNoMargin, FormatTwoDecimals, Medals.PlaceLowestFirst),
        new Column.Ranked("Avg (calls/s)", run => run.WriteApi.AvgRate, run => run.Margins.WriteApiRate, FormatTwoDecimals, Medals.PlaceHighestFirst),
        new Column.Plain("Peak (calls/s)", run => FormatTwoDecimals(run.WriteApi.PeakRate)),
        new Column.Plain("Min (calls/s)*", run => FormatTwoDecimals(run.WriteApi.MinRate)),
        new Column.Plain("Std Dev**", run => FormatTwoDecimals(run.WriteApi.StdDevRate)),
        new Column.Plain("CV%***", run => FormatOneDecimal(run.WriteApi.CvRate)),
        new Column.Plain("Avg Response Time (ms)****", run => FormatTwoDecimals(run.Report.Results.Phase4WriteApi?.AvgResponseTimeMs)),
        new Column.Ranked("P95 (ms)", run => (run.Report.Results.Phase4WriteApi?.P95ResponseTimeMs).ToOption(), run => (run.Report.Results.Phase4WriteApi?.P95MarginMs).ToOption(), FormatTwoDecimals, Medals.PlaceLowestFirst, AbsoluteMargin: true),
        new Column.Ranked("P99 (ms)", run => (run.Report.Results.Phase4WriteApi?.P99ResponseTimeMs).ToOption(), run => (run.Report.Results.Phase4WriteApi?.P99MarginMs).ToOption(), FormatTwoDecimals, Medals.PlaceLowestFirst, AbsoluteMargin: true),
        new Column.Plain("Ramp %†", run => FormatOneDecimal(run.WriteApiRamp)),
    ];

    /// <summary>
    /// The write API calls (<c>POST /instrument-status</c>) per second, highest average first. Only runs that have a
    /// write test are in it.
    /// </summary>
    public static readonly Table WriteApi = new(
        "### Write API Throughput (sorted by Avg - higher is better)",
        WriteApiColumns,
        runs => runs.OrderByDescending(run => run.WriteApi.AvgRate),
        ApiNotes);

    private static readonly IReadOnlyList<Column> CpuColumns =
    [
        Process,
        new Column.Ranked("CPU ms/event*", run => run.CpuMsPerEvent, run => run.Margins.CpuMsPerEvent, FormatThreeDecimals, Medals.PlaceLowestFirst),
        new Column.Ranked("CPU ms/call*", run => run.CpuMsPerCall, run => run.Margins.CpuMsPerCall, FormatThreeDecimals, Medals.PlaceLowestFirst),
        new Column.Ranked("CPU ms/write*", run => run.CpuMsPerWrite, run => run.Margins.CpuMsPerWrite, FormatThreeDecimals, Medals.PlaceLowestFirst),
        new Column.Plain("Avg CPU %**", run => FormatTwoDecimals(run.AverageCpu)),
        new Column.Plain("Peak CPU %**", run => FormatTwoDecimals(run.PeakCpu)),
        new Column.Plain("Events CPU %***", run => FormatTwoDecimals(run.EventsCpu)),
        new Column.Plain("API CPU %***", run => FormatTwoDecimals(run.ApiCpu)),
        new Column.Plain("Write CPU %***", run => FormatTwoDecimals(run.WriteApiCpu)),
    ];

    private static readonly IReadOnlyList<string> CpuNotes =
    [
        "*CPU ms/event, CPU ms/call and CPU ms/write: the CPU time the service spent per event consumed, per successful read call (GET /kpi) and per successful write call (POST /instrument-status), read from the operating system at the start and the end of each test. They compare the cost of the work, whatever its rate, so they are the ones ranked. ± is the 95 % margin from how much the service's CPU moved during the test, plus the two steps of the operating system's CPU clock (10 ms on Linux) each test's CPU time can be off by, over its work: in a short test of a cheap service, that step alone can be most of it. N/A for CPU ms/write in a run without a write test, or a report from before it was recorded.",
        "**Avg CPU % and Peak CPU %: not ranked. 100 % is one core. The API tests run for a fixed time, and a faster service answers more requests in it, so it spends more CPU per second: a lower CPU % can mean a slower service, not a cheaper one.",
        "***Events CPU %, API CPU % and Write CPU %: that CPU time over the event test's, the read API test's and the write API test's duration, not ranked for the same reason. Avg CPU % covers all three, so a service that finishes the events sooner has more of the API tests in it.",
    ];

    /// <summary>
    /// The service's CPU, cheapest per event first. Only the CPU time per unit of work is ranked: the CPU % of a
    /// fixed-duration test grows with the work done, so ranking it rewards the slowest service.
    /// </summary>
    public static readonly Table Cpu = new(
        "### Process CPU Usage (sorted by CPU ms/event - lower is better)",
        CpuColumns,
        runs => SortLowestFirst(runs, run => run.CpuMsPerEvent),
        CpuNotes);

    private static readonly IReadOnlyList<Column> MemoryColumns =
    [
        Process,
        new Column.Ranked("Avg Memory (MiB)", run => run.AverageMemory, run => run.AverageMemoryMargin, FormatTwoDecimals, Medals.PlaceLowestFirst),
        new Column.Ranked("Peak Memory (MiB)", run => run.PeakMemory, run => run.PeakMemoryMargin, FormatTwoDecimals, Medals.PlaceLowestFirst),
    ];

    private static readonly IReadOnlyList<string> MemoryNotes =
    [
        "Memory is the service's resident memory (RSS), sampled every 500 ms. It is a level, not a noisy average, so its samples give no interval; ±3.0% is the spread seen between identical runs of one service (up to 3.7 % in peak memory over five runs), so runs that close share a medal.",
    ];

    /// <summary>
    /// The service's memory, lowest average first, each value ± <see cref="RunMetrics.MemoryMarginShare"/> of it.
    /// </summary>
    public static readonly Table Memory = new(
        "### Process Memory Usage (sorted by Avg - lower is better)",
        MemoryColumns,
        runs => SortLowestFirst(runs, run => run.AverageMemory),
        MemoryNotes);

    private static readonly IReadOnlyList<string> SystemWideNotes =
    [
        "*The whole machine during each run, as context: the service is only part of it (the host's other processes, and under WSL2 the memory the VM holds), so these are not ranked.",
    ];

    private static readonly IReadOnlyList<Column> SystemWideColumns =
    [
        Process,
        new Column.Plain("Avg System CPU %", run => FormatTwoDecimals(run.AverageSystemCpu)),
        new Column.Plain("Peak System CPU %", run => FormatTwoDecimals(run.PeakSystemCpu)),
        new Column.Plain("Avg System Memory (MiB)", run => FormatTwoDecimals(run.AverageSystemMemory)),
    ];

    /// <summary>
    /// The whole machine's CPU and memory during each run, in the order the runs ran. Context, not ranked: they
    /// measure the machine, not the service.
    /// </summary>
    public static readonly Table SystemWide = new(
        "### System-Wide Metrics* (in run order - not ranked)",
        SystemWideColumns,
        runs => runs.OrderBy(run => run.Report.TestDate),
        SystemWideNotes);

    /// <summary>
    /// <paramref name="runs"/> by <paramref name="measure"/>, lowest first, with the runs that have no value (not
    /// measured) last.
    /// </summary>
    private static IEnumerable<RunMetrics> SortLowestFirst(IEnumerable<RunMetrics> runs, Func<RunMetrics, Option<double>> measure) =>
        runs.OrderBy(run => ToSortKey(run, measure));

    private static (bool Unmeasured, double Value) ToSortKey(RunMetrics run, Func<RunMetrics, Option<double>> measure)
    {
        var value = measure(run);
        return value.Match(measured => (false, measured.Value), unmeasured => (true, 0.0));
    }

    private static string FormatProcessName(RunMetrics run)
    {
        var name = run.Report.MonitoredProcess.Name;
        if (run.WasAborted)
        {
            return $"{name} (aborted)";
        }

        if (run.HasTooManyErrors)
        {
            return $"{name} (errors)";
        }

        if (run.HasStorageMismatch)
        {
            return $"{name} (not stored)";
        }

        if (run.HasIncompleteMonitoring)
        {
            return $"{name} (incomplete monitoring)";
        }

        return run.IsComparable ? name : $"{name} (other settings)";
    }

    /// <summary>The rows the service stored in the event test; "N/A" in a report from before they were counted.</summary>
    private static string FormatEventsStored(RunMetrics run)
    {
        return run.Report.Results.Phase2Consume.EventsStored is { } stored ? Formatting.FormatCount(stored) : "N/A";
    }

    private static string FormatWarmupEvents(WarmupResults? warmup) => warmup is null ? "N/A" : MarkUnsteady(warmup.Events, warmup.EventsSteady);

    private static string FormatWarmupApiCalls(WarmupResults? warmup) => warmup is null ? "N/A" : MarkUnsteady(warmup.ApiCalls, warmup.ApiSteady);

    private static string FormatWarmupWriteApiCalls(WarmupResults? warmup) => warmup is null ? "N/A" : MarkUnsteady(warmup.WriteApiCalls, warmup.WriteApiSteady);

    private static string MarkUnsteady(int count, bool steady) => steady ? Formatting.FormatCount(count) : $"{Formatting.FormatCount(count)}!";

    private static string FormatOneDecimal(Option<double> value) => Formatting.FormatNumber(value, 1);

    private static string FormatTwoDecimals(Option<double> value) => Formatting.FormatNumber(value, 2);

    private static string FormatTwoDecimals(double value) => Formatting.FormatNumber(value, 2);

    private static string FormatTwoDecimals(double? value)
    {
        var known = value.ToOption();
        return Formatting.FormatNumber(known, 2);
    }

    private static string FormatThreeDecimals(double value) => Formatting.FormatNumber(value, 3);

}
