namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// The comparison's seven tables: which columns each one shows, which of them are ranked and which way, and how its
/// rows are sorted. <see cref="MarkdownTable"/> writes them.
/// </summary>
internal static class Tables
{
    private static readonly Column Process = new Column.Plain("Process", run => run.Report.MonitoredProcess.Name);

    private static readonly IReadOnlyList<string> NoNotes = [];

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
        "****Response times as k6 measured them, per request. N/A for reports written before they were recorded.",
        "†Ramp %: how much slower the first 10 % of the samples were than the second half. Above 5 %, the service was still warming up during the measured phase, and its averages include that.",
    ];

    private static readonly IReadOnlyList<Column> RunsColumns =
    [
        new Column.Plain("Test Date (UTC)", run => Formatting.Date(run.Report.TestDate)),
        Process,
        new Column.Ranked("Runtime (s)", run => run.Report.TotalRuntimeSeconds, TwoDecimals, Medals.LowestFirst),
        new Column.Plain("Events", run => Formatting.Count(run.Report.Configuration.NumEvents)),
        new Column.Plain("API Duration", run => run.Report.Configuration.ApiDuration),
        new Column.Plain("Workers", run => Formatting.Count(run.Report.Configuration.ApiConcurrentWorkers)),
        new Column.Plain("Warmup (events / reads / writes)*", run => WarmupText(run.Report.Results.Phase0Warmup)),
    ];

    private static readonly IReadOnlyList<string> RunsNotes =
    [
        "*Warmup: the events, read API calls and write API calls the warmup made before the measured phases. A number marked ! wasn't steady yet: that part of the warmup reached its limit first. N/A for reports written before the warmup was recorded.",
    ];

    /// <summary>Every run, fastest first: when it ran, how long it took, and its configuration.</summary>
    public static readonly Table Runs = new(
        "## Test Runs Overview (sorted by Runtime - lower is better)",
        RunsColumns,
        runs => runs.OrderBy(run => run.Report.TotalRuntimeSeconds),
        RunsNotes);

    private static readonly IReadOnlyList<Column> EventsColumns =
    [
        Process,
        new Column.Ranked("Avg (events/s)", run => run.Events.AvgRate, TwoDecimals, Medals.HighestFirst),
        new Column.Ranked("Peak (events/s)", run => run.Events.PeakRate, TwoDecimals, Medals.HighestFirst),
        new Column.Ranked("Min (events/s)*", run => run.Events.MinRate, TwoDecimals, Medals.HighestFirst),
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
        new Column.Ranked("Total Requests", run => run.Report.Results.Phase3Api.TotalRequests, WholeNumber, Medals.HighestFirst),
        new Column.Ranked("Avg (calls/s)", run => run.Api.AvgRate, TwoDecimals, Medals.HighestFirst),
        new Column.Ranked("Peak (calls/s)", run => run.Api.PeakRate, TwoDecimals, Medals.HighestFirst),
        new Column.Ranked("Min (calls/s)*", run => run.Api.MinRate, TwoDecimals, Medals.HighestFirst),
        new Column.Plain("Std Dev**", run => TwoDecimals(run.Api.StdDevRate)),
        new Column.Plain("CV%***", run => OneDecimal(run.Api.CvRate)),
        new Column.Ranked("Avg Response Time (ms)****", run => run.Report.Results.Phase3Api.AvgResponseTimeMs ?? double.NaN, ThreeDecimals, Medals.LowestFirst),
        new Column.Ranked("P95 (ms)", run => run.Report.Results.Phase3Api.P95ResponseTimeMs ?? double.NaN, ThreeDecimals, Medals.LowestFirst),
        new Column.Ranked("P99 (ms)", run => run.Report.Results.Phase3Api.P99ResponseTimeMs ?? double.NaN, ThreeDecimals, Medals.LowestFirst),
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
        new Column.Ranked("Total Requests", run => run.Report.Results.Phase4WriteApi?.TotalRequests ?? 0, WholeNumber, Medals.HighestFirst),
        new Column.Ranked("Errors", run => run.Report.Results.Phase4WriteApi?.ErrorCount ?? 0, WholeNumber, Medals.LowestFirst),
        new Column.Ranked("Avg (calls/s)", run => run.WriteApi.AvgRate, TwoDecimals, Medals.HighestFirst),
        new Column.Ranked("Peak (calls/s)", run => run.WriteApi.PeakRate, TwoDecimals, Medals.HighestFirst),
        new Column.Ranked("Min (calls/s)*", run => run.WriteApi.MinRate, TwoDecimals, Medals.HighestFirst),
        new Column.Plain("Std Dev**", run => TwoDecimals(run.WriteApi.StdDevRate)),
        new Column.Plain("CV%***", run => OneDecimal(run.WriteApi.CvRate)),
        new Column.Ranked("Avg Response Time (ms)****", run => run.Report.Results.Phase4WriteApi?.AvgResponseTimeMs ?? double.NaN, ThreeDecimals, Medals.LowestFirst),
        new Column.Ranked("P95 (ms)", run => run.Report.Results.Phase4WriteApi?.P95ResponseTimeMs ?? double.NaN, ThreeDecimals, Medals.LowestFirst),
        new Column.Ranked("P99 (ms)", run => run.Report.Results.Phase4WriteApi?.P99ResponseTimeMs ?? double.NaN, ThreeDecimals, Medals.LowestFirst),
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
        new Column.Ranked("Avg CPU %", run => run.AverageCpu, TwoDecimals, Medals.LowestFirst),
        new Column.Ranked("Peak CPU %", run => run.PeakCpu, TwoDecimals, Medals.LowestFirst),
        new Column.Ranked("Events CPU %*", run => run.EventsCpu, TwoDecimals, Medals.LowestFirst),
        new Column.Ranked("API CPU %*", run => run.ApiCpu, TwoDecimals, Medals.LowestFirst),
        new Column.Ranked("CPU ms/event**", run => run.CpuMsPerEvent, ThreeDecimals, Medals.LowestFirst),
        new Column.Ranked("CPU ms/call**", run => run.CpuMsPerCall, ThreeDecimals, Medals.LowestFirst),
    ];

    private static readonly IReadOnlyList<string> CpuNotes =
    [
        "*Events CPU % and API CPU %: the average during the event test and during the API test. 100 % is one core. Avg CPU % covers both, so a service that finishes the events sooner has more of the API test in it.",
        "**CPU ms/event and CPU ms/call: the CPU time the service spent per event consumed and per API call. They compare the cost of the work, whatever its rate.",
    ];

    /// <summary>The service's CPU, lowest average first.</summary>
    public static readonly Table Cpu = new(
        "### Process CPU Usage (sorted by Avg CPU % - lower is better)",
        CpuColumns,
        runs => runs.OrderBy(run => run.AverageCpu),
        CpuNotes);

    private static readonly IReadOnlyList<Column> MemoryColumns =
    [
        Process,
        new Column.Ranked("Avg Memory (MB)", run => run.AverageMemory, TwoDecimals, Medals.LowestFirst),
        new Column.Ranked("Peak Memory (MB)", run => run.PeakMemory, TwoDecimals, Medals.LowestFirst),
    ];

    /// <summary>The service's memory, lowest average first.</summary>
    public static readonly Table Memory = new(
        "### Process Memory Usage (sorted by Avg - lower is better)",
        MemoryColumns,
        runs => runs.OrderBy(run => run.AverageMemory),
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
        new Column.Plain("Avg System Memory (MB)", run => TwoDecimals(run.AverageSystemMemory)),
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

    private static string WarmupText(WarmupResults? warmup) =>
        warmup is null
            ? "N/A"
            : $"{Amount(warmup.Events, warmup.EventsSteady)} / {Amount(warmup.ApiCalls, warmup.ApiSteady)} / {Amount(warmup.WriteApiCalls, warmup.WriteApiSteady)}";

    private static string Amount(int count, bool steady) => steady ? Formatting.Count(count) : $"{Formatting.Count(count)}!";

    private static string OneDecimal(double value) => Formatting.Number(value, 1);

    private static string TwoDecimals(double value) => Formatting.Number(value, 2);

    private static string ThreeDecimals(double value) => Formatting.Number(value, 3);

    private static string WholeNumber(double value) => Formatting.Count((int)value);
}
