namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// The comparison's eight tables: which columns each one shows, which of them are ranked and which way, and how its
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
    private static readonly Column Process = new Column.Plain("Process", ProcessName);

    private static readonly IReadOnlyList<string> NoNotes = [];

    /// <summary>The margin of a single value, taken as exact: it shares a medal only with the same value.</summary>
    private static readonly Func<RunMetrics, double> Exact = _ => 0;

    private static readonly IReadOnlyList<string> RunsNotes =
    [
        "*Runtime: not ranked. It includes the warmup, which a JIT runtime needs longer for and which the warmup table already ranks.",
        "**Events Stored: the rows in the service's database after the event test, which started empty: one per event when the service stored every event it answered. N/A for reports written before they were counted.",
    ];

    private static readonly IReadOnlyList<string> EventsNotes =
    [
        "*Min (events/s): Lowest throughput recorded during testing (excludes zero values). Higher values indicate better worst-case performance.",
        "**Std Dev: Standard deviation of the throughput. Not ranked: it shows whether a service runs steadily or in bursts, and a slower service varies less.",
        "***CV%: Coefficient of variation (std dev / mean × 100), the variation relative to the average. Not ranked, for the same reason.",
        "†Ramp %: how much slower the first 10 % of the samples were than the second half. Above 5 %, the service was still warming up during the measured phase, and its averages include that.",
    ];

    private static readonly IReadOnlyList<string> ApiNotes =
    [
        "*Min (calls/s): Lowest throughput recorded during testing (excludes zero values). Higher values indicate better worst-case performance.",
        "**Std Dev: Standard deviation of the throughput. Not ranked: it shows whether a service runs steadily or in bursts, and a slower service varies less.",
        "***CV%: Coefficient of variation (std dev / mean × 100), the variation relative to the average. Not ranked, for the same reason.",
        "Successful Requests, Avg, Peak and Min (calls/s) and the response times count the successful requests only: a failed request, such as a 500 or a 404, is the cheapest answer a server can give. Reports written before this counted every request.",
        "Errors and Error %: the failed requests (an unexpected status, or no answer), and their share of all requests, which is ranked: runs of different lengths make different counts. A run with more than 0.1 % failed requests gets no medal: the service was failing, not just slow.",
        "****Response times as k6 measured them, per request. N/A for reports written before they were recorded.",
        "†Ramp %: how much slower the first 10 % of the samples were than the second half. Above 5 %, the service was still warming up during the measured phase, and its averages include that.",
    ];

    private static readonly IReadOnlyList<Column> RunsColumns =
    [
        new Column.Plain("Test Date (UTC)", run => Formatting.Date(run.Report.TestDate)),
        Process,
        new Column.Plain("Runtime (s)*", run => TwoDecimals(run.Report.TotalRuntimeSeconds)),
        new Column.Plain("Events", run => Formatting.Count(run.Report.Configuration.NumEvents)),
        new Column.Plain("Events Stored**", EventsStored),
        new Column.Plain("API Duration", run => run.Report.Configuration.ApiDuration),
        new Column.Plain("Workers", run => Formatting.Count(run.Report.Configuration.ApiConcurrentWorkers)),
    ];

    /// <summary>Every run, shortest first: when it ran, how long it took, and its configuration. Not ranked.</summary>
    public static readonly Table Runs = new(
        "## Test Runs Overview (sorted by Runtime - not ranked)",
        RunsColumns,
        runs => LowestFirst(runs, run => run.Report.TotalRuntimeSeconds),
        RunsNotes);

    private static readonly IReadOnlyList<Column> WarmupColumns =
    [
        Process,
        new Column.Ranked("Total (s)*", run => WarmupSeconds(run.Report.Results.Phase0Warmup), Exact, TwoDecimals, Medals.LowestFirst),
        new Column.Plain("Events**", run => EventsAmount(run.Report.Results.Phase0Warmup)),
        new Column.Plain("Events (s)", run => TwoDecimals(run.Report.Results.Phase0Warmup?.EventsSeconds ?? double.NaN)),
        new Column.Plain("Read Calls**", run => ApiAmount(run.Report.Results.Phase0Warmup)),
        new Column.Plain("Read (s)", run => TwoDecimals(run.Report.Results.Phase0Warmup?.ApiSeconds ?? double.NaN)),
        new Column.Plain("Write Calls**", run => WriteApiAmount(run.Report.Results.Phase0Warmup)),
        new Column.Plain("Write (s)", run => TwoDecimals(run.Report.Results.Phase0Warmup?.WriteApiSeconds ?? double.NaN)),
    ];

    private static readonly IReadOnlyList<string> WarmupNotes =
    [
        "*Total (s): how long the warmup took until each part's rate was steady: events, then read API calls, then write API calls. A JIT runtime needs longer than a native one; this is the time it pays before it runs at full speed.",
        "**A count marked ! wasn't steady yet: that part of the warmup reached its limit first, so its time is a lower bound.",
    ];

    /// <summary>
    /// How long each run's warmup took to reach a steady rate, and how much it did, shortest first. Only runs whose
    /// report recorded the warmup are in it.
    /// </summary>
    public static readonly Table Warmup = new(
        "### Warmup: Time to Steady State (sorted by Total - lower is better)",
        WarmupColumns,
        runs => LowestFirst(runs, run => WarmupSeconds(run.Report.Results.Phase0Warmup)),
        WarmupNotes);

    private static readonly IReadOnlyList<Column> EventsColumns =
    [
        Process,
        new Column.Ranked("Avg (events/s)", run => run.Events.AvgRate, run => run.Margins.EventsRate, TwoDecimals, Medals.HighestFirst),
        new Column.Ranked("Peak (events/s)", run => run.Events.PeakRate, Exact, TwoDecimals, Medals.HighestFirst),
        new Column.Ranked("Min (events/s)*", run => run.Events.MinRate, Exact, TwoDecimals, Medals.HighestFirst),
        new Column.Plain("Std Dev**", run => TwoDecimals(run.Events.StdDevRate)),
        new Column.Plain("CV%***", run => OneDecimal(run.Events.CvRate)),
        new Column.Plain("Ramp %†", run => OneDecimal(run.EventsRamp)),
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
        new Column.Ranked("Successful Requests", run => run.Report.Results.Phase3Api.SuccessCount, run => run.Margins.SuccessfulRequests, WholeNumber, Medals.HighestFirst),
        new Column.Plain("Errors", run => Formatting.Count(run.Report.Results.Phase3Api.ErrorCount)),
        new Column.Ranked("Error %", run => run.ApiErrorPercent, Exact, TwoDecimals, Medals.LowestFirst),
        new Column.Ranked("Avg (calls/s)", run => run.Api.AvgRate, run => run.Margins.ApiRate, TwoDecimals, Medals.HighestFirst),
        new Column.Ranked("Peak (calls/s)", run => run.Api.PeakRate, Exact, TwoDecimals, Medals.HighestFirst),
        new Column.Ranked("Min (calls/s)*", run => run.Api.MinRate, Exact, TwoDecimals, Medals.HighestFirst),
        new Column.Plain("Std Dev**", run => TwoDecimals(run.Api.StdDevRate)),
        new Column.Plain("CV%***", run => OneDecimal(run.Api.CvRate)),
        new Column.Ranked("Avg Response Time (ms)****", run => run.Report.Results.Phase3Api.AvgResponseTimeMs ?? double.NaN, Exact, ThreeDecimals, Medals.LowestFirst),
        new Column.Ranked("P95 (ms)", run => run.Report.Results.Phase3Api.P95ResponseTimeMs ?? double.NaN, Exact, ThreeDecimals, Medals.LowestFirst),
        new Column.Ranked("P99 (ms)", run => run.Report.Results.Phase3Api.P99ResponseTimeMs ?? double.NaN, Exact, ThreeDecimals, Medals.LowestFirst),
        new Column.Plain("Ramp %†", run => OneDecimal(run.ApiRamp)),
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
        new Column.Ranked("Successful Requests", run => run.Report.Results.Phase4WriteApi?.SuccessCount ?? 0, run => run.Margins.WriteApiSuccessfulRequests, WholeNumber, Medals.HighestFirst),
        new Column.Plain("Errors", run => Formatting.Count(run.Report.Results.Phase4WriteApi?.ErrorCount ?? 0)),
        new Column.Ranked("Error %", run => run.WriteApiErrorPercent, Exact, TwoDecimals, Medals.LowestFirst),
        new Column.Ranked("Avg (calls/s)", run => run.WriteApi.AvgRate, run => run.Margins.WriteApiRate, TwoDecimals, Medals.HighestFirst),
        new Column.Ranked("Peak (calls/s)", run => run.WriteApi.PeakRate, Exact, TwoDecimals, Medals.HighestFirst),
        new Column.Ranked("Min (calls/s)*", run => run.WriteApi.MinRate, Exact, TwoDecimals, Medals.HighestFirst),
        new Column.Plain("Std Dev**", run => TwoDecimals(run.WriteApi.StdDevRate)),
        new Column.Plain("CV%***", run => OneDecimal(run.WriteApi.CvRate)),
        new Column.Ranked("Avg Response Time (ms)****", run => run.Report.Results.Phase4WriteApi?.AvgResponseTimeMs ?? double.NaN, Exact, ThreeDecimals, Medals.LowestFirst),
        new Column.Ranked("P95 (ms)", run => run.Report.Results.Phase4WriteApi?.P95ResponseTimeMs ?? double.NaN, Exact, ThreeDecimals, Medals.LowestFirst),
        new Column.Ranked("P99 (ms)", run => run.Report.Results.Phase4WriteApi?.P99ResponseTimeMs ?? double.NaN, Exact, ThreeDecimals, Medals.LowestFirst),
        new Column.Plain("Ramp %†", run => OneDecimal(run.WriteApiRamp)),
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
        new Column.Ranked("CPU ms/event*", run => run.CpuMsPerEvent, run => run.Margins.CpuMsPerEvent, ThreeDecimals, Medals.LowestFirst),
        new Column.Ranked("CPU ms/call*", run => run.CpuMsPerCall, run => run.Margins.CpuMsPerCall, ThreeDecimals, Medals.LowestFirst),
        new Column.Plain("Avg CPU %**", run => TwoDecimals(run.AverageCpu)),
        new Column.Plain("Peak CPU %**", run => TwoDecimals(run.PeakCpu)),
        new Column.Plain("Events CPU %***", run => TwoDecimals(run.EventsCpu)),
        new Column.Plain("API CPU %***", run => TwoDecimals(run.ApiCpu)),
    ];

    private static readonly IReadOnlyList<string> CpuNotes =
    [
        "*CPU ms/event and CPU ms/call: the CPU time the service spent per event consumed and per successful API call, read from the operating system at the start and the end of each test. They compare the cost of the work, whatever its rate, so they are the ones ranked.",
        "**Avg CPU % and Peak CPU %: not ranked. 100 % is one core. The API tests run for a fixed time, and a faster service answers more requests in it, so it spends more CPU per second: a lower CPU % can mean a slower service, not a cheaper one.",
        "***Events CPU % and API CPU %: that CPU time over the event test's and the API test's duration, not ranked for the same reason. Avg CPU % covers both, so a service that finishes the events sooner has more of the API test in it.",
    ];

    /// <summary>
    /// The service's CPU, cheapest per event first. Only the CPU time per unit of work is ranked: the CPU % of a
    /// fixed-duration test grows with the work done, so ranking it rewards the slowest service.
    /// </summary>
    public static readonly Table Cpu = new(
        "### Process CPU Usage (sorted by CPU ms/event - lower is better)",
        CpuColumns,
        runs => LowestFirst(runs, run => run.CpuMsPerEvent),
        CpuNotes);

    private static readonly IReadOnlyList<Column> MemoryColumns =
    [
        Process,
        new Column.Ranked("Avg Memory (MiB)", run => run.AverageMemory, Exact, TwoDecimals, Medals.LowestFirst),
        new Column.Ranked("Peak Memory (MiB)", run => run.PeakMemory, Exact, TwoDecimals, Medals.LowestFirst),
    ];

    /// <summary>The service's memory, lowest average first.</summary>
    public static readonly Table Memory = new(
        "### Process Memory Usage (sorted by Avg - lower is better)",
        MemoryColumns,
        runs => LowestFirst(runs, run => run.AverageMemory),
        NoNotes);

    private static readonly IReadOnlyList<string> SystemWideNotes =
    [
        "*The whole machine during each run, as context: the service is only part of it (the host's other processes, and under WSL2 the memory the VM holds), so these are not ranked.",
    ];

    private static readonly IReadOnlyList<Column> SystemWideColumns =
    [
        Process,
        new Column.Plain("Avg System CPU %", run => TwoDecimals(run.AverageSystemCpu)),
        new Column.Plain("Peak System CPU %", run => TwoDecimals(run.PeakSystemCpu)),
        new Column.Plain("Avg System Memory (MiB)", run => TwoDecimals(run.AverageSystemMemory)),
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
    /// <paramref name="runs"/> by <paramref name="measure"/>, lowest first, with the runs that have no value (NaN, not
    /// measured) last: <c>OrderBy</c> alone puts NaN first, at the top of a "lower is better" table.
    /// </summary>
    private static IEnumerable<RunMetrics> LowestFirst(IEnumerable<RunMetrics> runs, Func<RunMetrics, double> measure) =>
        runs.OrderBy(run => IsUnmeasured(run, measure)).ThenBy(measure);

    private static bool IsUnmeasured(RunMetrics run, Func<RunMetrics, double> measure)
    {
        var value = measure(run);
        return double.IsNaN(value);
    }

    private static string ProcessName(RunMetrics run)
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
    private static string EventsStored(RunMetrics run) =>
        run.Report.Results.Phase2Consume.EventsStored is { } stored ? Formatting.Count(stored) : "N/A";

    private static double WarmupSeconds(WarmupResults? warmup) =>
        warmup is null ? double.NaN : warmup.EventsSeconds + warmup.ApiSeconds + warmup.WriteApiSeconds;

    private static string EventsAmount(WarmupResults? warmup) => warmup is null ? "N/A" : Marked(warmup.Events, warmup.EventsSteady);

    private static string ApiAmount(WarmupResults? warmup) => warmup is null ? "N/A" : Marked(warmup.ApiCalls, warmup.ApiSteady);

    private static string WriteApiAmount(WarmupResults? warmup) => warmup is null ? "N/A" : Marked(warmup.WriteApiCalls, warmup.WriteApiSteady);

    private static string Marked(int count, bool steady) => steady ? Formatting.Count(count) : $"{Formatting.Count(count)}!";

    private static string OneDecimal(double value) => Formatting.Number(value, 1);

    private static string TwoDecimals(double value) => Formatting.Number(value, 2);

    private static string ThreeDecimals(double value) => Formatting.Number(value, 3);

    private static string WholeNumber(double value) => Formatting.Count((int)value);
}
