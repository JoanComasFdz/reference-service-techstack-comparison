using PerformanceTester.Functional;
using PerformanceTester.Reporting.Tests.Files;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Reporting.Tests.Comparisons;

/// <summary>
/// Reports to compare: the report with samples, under another service's name and runtime, and the figures its summary
/// stores (<see cref="RunSummary"/>) changed as each test needs.
/// </summary>
internal static class Runs
{
    /// <summary>
    /// The report of <paramref name="service"/>, whose process ran at <paramref name="cpu"/> % (average and peak)
    /// through its event test, and has no CPU time for its API test. Its margins are 0 (exact), so a test sets the ones
    /// it needs (<see cref="WithEventsAverage"/>, <see cref="WithUnknownMargins"/>).
    /// </summary>
    public static TestReport Of(string service, double runtime, double cpu)
    {
        var report = Reports.WithSamples();
        var process = report.MonitoredProcess with { Name = service };
        var consume = report.Results.Phase2Consume with { EventsStored = report.Configuration.NumEvents };
        var results = report.Results with { Phase2Consume = consume };
        var named = report with { MonitoredProcess = process, TotalRuntimeSeconds = runtime, Results = results };
        var serviceCpu = Reports.Summary.Service.Cpu! with { Avg = cpu, Max = cpu };
        var use = Reports.Summary.Service with { Cpu = serviceCpu };
        var events = Reports.Summary.Events with { Margin = 0 };
        var api = Reports.Summary.Api with { Margin = 0 };
        var writeApi = Reports.Summary.WriteApi with { Margin = 0 };
        var exact = Reports.Summary.Cpu with { MsPerEventMargin = 0, MsPerCallMargin = 0 };
        var summary = Reports.Summary with { Service = use, Events = events, Api = api, WriteApi = writeApi, Cpu = exact };
        var summarised = named with { Summary = summary };
        return WithCpuFigures(summarised, cpu, null);
    }

    /// <summary><paramref name="report"/>, its service not measured: no CPU or memory, and no CPU time.</summary>
    public static TestReport MarkUnmeasured(TestReport report)
    {
        var summary = report.Summary! with { Service = new ResourceUse(), Cpu = new CpuPerWork() };
        return report with { Summary = summary };
    }

    /// <summary>
    /// <paramref name="report"/>, its events at <paramref name="average"/> events per second ± <paramref name="margin"/>,
    /// as its event test measured them.
    /// </summary>
    public static TestReport WithEventsAverage(TestReport report, double average, double margin)
    {
        var consume = report.Results.Phase2Consume with { ThroughputEventsPerSec = average };
        var results = report.Results with { Phase2Consume = consume };
        var events = report.Summary!.Events with { AvgRate = average, Margin = margin };
        var summary = report.Summary with { Events = events };
        return report with { Results = results, Summary = summary };
    }

    /// <summary>
    /// <paramref name="report"/>, the margins of its event test unknown (null, as the test stores them when there were
    /// too few samples to estimate them): its events per second and its CPU time per event.
    /// </summary>
    public static TestReport WithUnknownMargins(TestReport report)
    {
        var events = report.Summary!.Events with { Margin = null };
        var cpu = report.Summary.Cpu with { MsPerEventMargin = null };
        var summary = report.Summary with { Events = events, Cpu = cpu };
        return report with { Summary = summary };
    }

    /// <summary><paramref name="report"/>, its event test's start <paramref name="ramp"/> % slower than its second half.</summary>
    public static TestReport WithEventsRamp(TestReport report, double ramp)
    {
        var events = report.Summary!.Events with { RampPercent = ramp };
        var summary = report.Summary with { Events = events };
        return report with { Summary = summary };
    }

    /// <summary><paramref name="report"/> with <paramref name="stored"/> rows stored in its event test.</summary>
    public static TestReport WithEventsStored(TestReport report, int? stored)
    {
        var consume = report.Results.Phase2Consume with { EventsStored = stored };
        var results = report.Results with { Phase2Consume = consume };
        return report with { Results = results };
    }

    /// <summary>
    /// <paramref name="report"/>, its process monitor with this coverage of the measured window, and the other monitors
    /// with full coverage.
    /// </summary>
    public static TestReport WithServiceCoverage(TestReport report, int samples, double largestGap, string? stopReason)
    {
        var full = new MonitorCoverage { Samples = 60, LargestGapSeconds = 0.5 };
        var service = new MonitorCoverage { Samples = samples, LargestGapSeconds = largestGap, StopReason = stopReason };
        var monitoring = new MonitoringCoverage { Service = service, System = full, RabbitMq = full, Postgres = full };
        return report with { Monitoring = monitoring };
    }

    /// <summary><paramref name="report"/>, its write API test with <paramref name="stored"/> rows stored.</summary>
    public static TestReport WithWritesStored(TestReport report, int stored)
    {
        var writeApi = report.Results.Phase4WriteApi! with { RowsStored = stored };
        var results = report.Results with { Phase4WriteApi = writeApi };
        return report with { Results = results };
    }

    /// <summary><paramref name="report"/>, its service at <paramref name="mebibytes"/> of memory, average and peak.</summary>
    public static TestReport WithMemory(TestReport report, double mebibytes)
    {
        var memory = report.Summary!.Service.Memory! with { Avg = mebibytes, Max = mebibytes };
        var use = report.Summary.Service with { Memory = memory };
        var summary = report.Summary with { Service = use };
        return report with { Summary = summary };
    }

    /// <summary>
    /// <paramref name="report"/> with the API response times k6 measured, each percentile ± <paramref name="margin"/>
    /// ms; null for a report that predates them.
    /// </summary>
    public static TestReport WithResponseTimes(TestReport report, double? average, double? p95, double? p99, double margin = 0.01)
    {
        double? p95Margin = p95 is null ? null : margin;
        double? p99Margin = p99 is null ? null : margin;
        var api = report.Results.Phase3Api with
        {
            AvgResponseTimeMs = average,
            P95ResponseTimeMs = p95,
            P99ResponseTimeMs = p99,
            P95MarginMs = p95Margin,
            P99MarginMs = p99Margin,
        };
        var results = report.Results with { Phase3Api = api };
        return report with { Results = results };
    }

    /// <summary>
    /// <paramref name="report"/> with a write API test: <paramref name="requests"/> requests, all successful, at
    /// <paramref name="rate"/> calls per second in each of its two samples.
    /// </summary>
    public static TestReport WithWriteTest(TestReport report, int requests, double rate)
    {
        var writeApi = report.Results.Phase3Api with
        {
            TotalRequests = requests,
            SuccessCount = requests,
            SuccessPercentage = 100,
            ErrorCount = 0,
            ErrorPercentage = 0,
            ThroughputCallsPerSec = rate,
        };
        var results = report.Results with { Phase4WriteApi = writeApi };
        var writeSummary = new ThroughputSummary
        {
            AvgRate = rate,
            PeakRate = rate,
            MinRate = rate,
            StdDevRate = 0,
            CvRate = 0,
            AvgResponseTimeMs = 1000 / rate,
            TotalSamples = 2,
            TotalCount = requests,
            Margin = 0,
        };
        var summary = report.Summary! with { WriteApi = writeSummary };
        return report with { Results = results, Summary = summary };
    }

    /// <summary>
    /// <paramref name="report"/> with its write API test's CPU as the test stores it: <paramref name="msPerWrite"/> ms
    /// ± <paramref name="margin"/> a successful write call, at <paramref name="percent"/> % of a core.
    /// </summary>
    public static TestReport WithWriteCpu(TestReport report, double msPerWrite, double margin, double percent)
    {
        var cpu = report.Summary!.Cpu with { MsPerWrite = msPerWrite, MsPerWriteMargin = margin, WriteApiPercent = percent };
        var summary = report.Summary with { Cpu = cpu };
        return report with { Summary = summary };
    }

    /// <summary>
    /// <paramref name="report"/>, its service at <paramref name="eventsCpu"/> % through the event test and
    /// <paramref name="apiCpu"/> % through the API test (averaging both, peaking at the higher), and the CPU time per
    /// event and per call that gives (<see cref="WithCpuFigures"/>).
    /// </summary>
    public static TestReport WithPhaseCpu(TestReport report, double eventsCpu, double apiCpu)
    {
        var average = (eventsCpu + apiCpu) / 2;
        var peak = Math.Max(eventsCpu, apiCpu);
        var serviceCpu = report.Summary!.Service.Cpu! with { Avg = average, Max = peak };
        var use = report.Summary.Service with { Cpu = serviceCpu };
        var summary = report.Summary with { Service = use };
        var withUse = report with { Summary = summary };
        return WithCpuFigures(withUse, eventsCpu, apiCpu);
    }

    /// <summary>
    /// <paramref name="report"/> with its event test <paramref name="seconds"/> long: it consumed the same events
    /// sooner, at the same CPU %, so with less CPU time per event.
    /// </summary>
    public static TestReport WithEventTestOf(TestReport report, double seconds)
    {
        var end = report.PhaseTimestamps.Phase2Start + seconds;
        var phases = report.PhaseTimestamps with { Phase2End = end };
        var shorter = report with { PhaseTimestamps = phases };
        return WithCpuFigures(shorter, report.Summary!.Cpu.EventsPercent, report.Summary.Cpu.ApiPercent);
    }

    /// <summary>
    /// <paramref name="report"/>, its CPU figures as the test stores them for a service at <paramref name="eventsCpu"/> %
    /// of a core through the whole event test and <paramref name="apiCpu"/> % through the whole API test: CPU time =
    /// percent × the phase's duration, per event and per successful call. Null where the phase has no CPU time.
    /// </summary>
    private static TestReport WithCpuFigures(TestReport report, double? eventsCpu, double? apiCpu)
    {
        var phases = report.PhaseTimestamps;
        var eventsSeconds = phases.Phase2End - phases.Phase2Start;
        var apiSeconds = phases.Phase3End - phases.Phase3Start;
        var cpu = report.Summary!.Cpu with
        {
            EventsPercent = eventsCpu,
            ApiPercent = apiCpu,
            MsPerEvent = eventsCpu / 100 * eventsSeconds * 1000 / report.Configuration.NumEvents,
            MsPerCall = apiCpu / 100 * apiSeconds * 1000 / report.Results.Phase3Api.SuccessCount,
        };
        var summary = report.Summary with { Cpu = cpu };
        return report with { Summary = summary };
    }

    /// <summary>
    /// <paramref name="report"/> with <paramref name="failed"/> of its read API test's <paramref name="requests"/>
    /// failed.
    /// </summary>
    public static TestReport WithReadErrors(TestReport report, int requests, int failed)
    {
        var api = report.Results.Phase3Api with
        {
            TotalRequests = requests,
            SuccessCount = requests - failed,
            ErrorCount = failed,
        };
        var results = report.Results with { Phase3Api = api };
        var counted = report with { Results = results };
        return WithCpuFigures(counted, report.Summary!.Cpu.EventsPercent, report.Summary.Cpu.ApiPercent);
    }

    /// <summary>
    /// <paramref name="report"/> with a recorded warmup that ran 78.75 s, its read API part steady unless
    /// <paramref name="apiSteady"/> says otherwise, and lost
    /// <paramref name="eventsLost"/> + 0.50 + 0.25 s before full speed, ± 0.5 s (√(0.3² + 0.4² + 0²)).
    /// </summary>
    public static TestReport WithWarmup(TestReport report, double eventsLost = 1.25, bool apiSteady = true)
    {
        var warmup = new WarmupResults
        {
            Mode = "until-steady",
            Events = 6000,
            EventsSteady = true,
            EventsSeconds = 13.5,
            ApiCalls = 60000,
            ApiSteady = apiSteady,
            ApiSeconds = 45.25,
            WriteApiCalls = 12000,
            WriteApiSteady = true,
            WriteApiSeconds = 20,
            EventsLostSeconds = eventsLost,
            EventsLostMarginSeconds = 0.3,
            ApiLostSeconds = 0.5,
            ApiLostMarginSeconds = 0.4,
            WriteApiLostSeconds = 0.25,
            WriteApiLostMarginSeconds = 0,
        };
        var results = report.Results with { Phase0Warmup = warmup };
        return report with { Results = results };
    }

    /// <summary><paramref name="report"/> with its read API test aborted for <paramref name="reason"/>.</summary>
    public static TestReport MarkAborted(TestReport report, string reason)
    {
        var api = report.Results.Phase3Api with { WasAborted = true, AbortReason = reason };
        var results = report.Results with { Phase3Api = api };
        return report with { Results = results };
    }

    /// <summary><paramref name="report"/> with its write API test aborted.</summary>
    public static TestReport WriteAborted(TestReport report)
    {
        var writeApi = report.Results.Phase4WriteApi! with { WasAborted = true, AbortReason = "the service is down" };
        var results = report.Results with { Phase4WriteApi = writeApi };
        return report with { Results = results };
    }

    /// <summary><paramref name="reports"/> as the reports to compare.</summary>
    public static ReportsToCompare ToCompare(params TestReport[] reports) =>
        // Every test passes at least one report.
        ReportsToCompare.Parse(reports).OrThrow();
}
