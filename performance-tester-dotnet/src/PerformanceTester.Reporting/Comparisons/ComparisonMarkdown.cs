using System.Globalization;
using PerformanceTester.Functional;
using PerformanceTester.Reporting.Files;
using PerformanceTester.Reporting.ValueObjects;
using Line = PerformanceTester.Reporting.ValueObjects.Line;

namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// The Markdown comparison of several runs: what it compares, the machine and the runs, the runs side by side
/// (<see cref="AtAGlance"/>), then the tables ranking them (the write API's only when a run has a write test) with medals, then the
/// highlights. Nothing is written here.
/// </summary>
internal static class ComparisonMarkdown
{
    /// <summary>
    /// The comparison's file name, next to the reports': <c>test-report-{yyyyMMdd_HHmmss}-summary.md</c>, with the
    /// date of the latest run.
    /// </summary>
    public static string ToFileName(ReportsToCompare reports)
    {
        var latest = reports.Value.Max(report => report.TestDate);
        var timestamp = latest.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
        return $"{ReportFiles.Prefix}{timestamp}-summary.md";
    }

    /// <summary>How the medals treat noise, above the first ranked table.</summary>
    private static readonly IReadOnlyList<string> MedalsNote =
    [
        "**Medals and noise:** a value marked ± is a run's average, with the 95 % interval of that average from the run's own samples (neighbouring samples that move together count as fewer); the warmup's time lost carries its interval in seconds. A run shares a place's medal when its gap to that place's best run is within the noise of both (their intervals combined, √(a² + b²)). A value marked ±? has too few samples (or too few independent ones, as in a run still ramping up, or an event test of a few seconds) to estimate its noise: it shares the place of the run it is compared with, however large the gap looks, so a longer test is what tells them apart. P95 and P99 carry ± in milliseconds, the 95 % interval of the percentile from the run's own requests; memory carries ±3.0%, the spread seen between identical runs, since its samples give no interval. Peaks and minimums of a throughput are one 500 ms window each, so they are shown, not ranked; error % is counted, so exact. The interval covers the noise inside a run, not what changes from one run to the next.",
        string.Empty,
    ];

    /// <summary>
    /// What the comparison is for, below its heading: a baseline of trade-offs, and the settings that make one. A
    /// report pasted on its own still says what it measures.
    /// </summary>
    private static IReadOnlyList<string> DescribePurpose(TestReport reference)
    {
        var workers = reference.Configuration.ApiConcurrentWorkers;
        IReadOnlyList<string> beyond = workers == 1
            ? []
            : [$"**⚠️ Beyond the baseline:** these runs used {Formatting.FormatCount(workers)} API workers, not 1, so calls per second and response times no longer measure one client's round trip. Don't compare them with 1-worker runs.", string.Empty];
        return
        [
            "## What This Compares",
            string.Empty,
            "**A baseline, not a race.** Every service does the same work on its framework's defaults: it consumes events one at a time and stores each one, and one API client waits for each answer before sending the next call. The tables show what each stack delivers and what it costs before anyone tunes it, so its trade-offs can be weighed: speed (events and calls per second), CPU (time per event and per call), memory, and warmup (how long a JIT runtime needs to reach full speed, which matters for short bursts). No stack wins every measure. It doesn't measure how much load a stack can take, how far it can be tuned, or many clients and parallel processing. Each service's README says which libraries it uses and where it deviates from the common setup: two services on the same language can differ in more than their runtime, such as how they reach the database.",
            string.Empty,
            .. beyond,
        ];
    }

    /// <summary>The comparison's lines, the same in every culture, each without a line break.</summary>
    /// <param name="reports">The runs compared.</param>
    /// <param name="generatedAt">When the comparison is made (UTC).</param>
    /// <param name="runtimeVersion">The .NET version the comparison runs on.</param>
    public static IReadOnlyList<Line> Render(ReportsToCompare reports, DateTime generatedAt, System.Version runtimeVersion)
    {
        var generated = Formatting.FormatUtcDate(generatedAt);
        var measured = reports.Value.Select(Metrics.Measure).ToList();
        var runs = Comparability.Mark(measured);
        var reference = runs.First(run => run.IsComparable).Report;
        var environment = TestEnvironment.Render(reports, reference, runtimeVersion);
        var overview = MarkdownTable.Render(Tables.Runs, runs);
        var aborted = DescribeAborted(runs);
        var failing = DescribeFailing(runs);
        var notStored = DescribeNotStored(runs);
        var incompleteMonitoring = DescribeIncompleteMonitoring(runs);
        var otherSettings = DescribeOtherSettings(runs);
        var warmup = RenderWarmup(runs);
        var events = MarkdownTable.Render(Tables.Events, runs);
        var api = MarkdownTable.Render(Tables.Api, runs);
        var writeApi = WriteApiLines(runs);
        var cpu = MarkdownTable.Render(Tables.Cpu, runs);
        var memory = MarkdownTable.Render(Tables.Memory, runs);
        var systemWide = MarkdownTable.Render(Tables.SystemWide, runs);
        var highlights = Highlights.Render(runs);
        var purpose = DescribePurpose(reference);
        var atAGlance = AtAGlance.Render(runs);
        IReadOnlyList<string> texts =
        [
            "# Baseline Comparison Report",
            string.Empty,
            $"**Generated:** {generated}",
            string.Empty,
            .. purpose,
            .. environment,
            .. overview,
            .. aborted,
            .. failing,
            .. notStored,
            .. incompleteMonitoring,
            .. otherSettings,
            .. MedalsNote,
            .. atAGlance,
            "## Throughput Comparison",
            string.Empty,
            .. events,
            .. api,
            .. writeApi,
            .. warmup,
            "## Resource Usage Comparison",
            string.Empty,
            .. cpu,
            .. memory,
            .. systemWide,
            .. highlights,
        ];
        return texts.Select(ToLine).ToList();
    }

    /// <summary>
    /// A warning that names each aborted run and why its API test stopped; nothing when every run completed. These
    /// runs are shown in the tables, but get no medal and no highlight.
    /// </summary>
    private static IReadOnlyList<string> DescribeAborted(IReadOnlyList<RunMetrics> runs)
    {
        var aborted = runs.Where(run => run.WasAborted).ToList();
        if (aborted.Count == 0)
        {
            return [];
        }

        var reasons = aborted.SelectMany(AbortReasons).Select(reason => $"- {reason}");
        return
        [
            "**⚠️ Aborted runs:** their API test stopped early, so their numbers are partial. They are shown, but get no medal and no highlight.",
            string.Empty,
            .. reasons,
            string.Empty,
        ];
    }

    /// <summary>
    /// A warning that names each run whose read or write API test failed more than
    /// <see cref="RunMetrics.MaxErrorPercent"/> of its requests, with how many; nothing when none did. These runs are
    /// shown in the tables, but get no medal and no highlight.
    /// </summary>
    private static IReadOnlyList<string> DescribeFailing(IReadOnlyList<RunMetrics> runs)
    {
        var failing = runs.Where(run => run.HasTooManyErrors).ToList();
        if (failing.Count == 0)
        {
            return [];
        }

        var threshold = Formatting.FormatNumber(RunMetrics.MaxErrorPercent, 1);
        var counts = failing.SelectMany(DescribeErrorCounts).Select(count => $"- {count}");
        return
        [
            $"**⚠️ Runs with failed requests:** more than {threshold} % of their read or write API requests failed, so the service was failing, not just slow. They are shown, but get no medal and no highlight.",
            string.Empty,
            .. counts,
            string.Empty,
        ];
    }

    /// <summary>
    /// A warning that names each run whose service didn't store the work it answered for, and what doesn't match;
    /// nothing when every service did. These runs are shown in the tables, but get no medal and no highlight.
    /// </summary>
    private static IReadOnlyList<string> DescribeNotStored(IReadOnlyList<RunMetrics> runs)
    {
        var notStored = runs.Where(run => run.HasStorageMismatch).ToList();
        if (notStored.Count == 0)
        {
            return [];
        }

        var mismatches = notStored.SelectMany(run => PrefixWithService(run, run.StorageMismatches));
        return
        [
            "**⚠️ Runs whose stored rows don't match their work:** each event the service answers and each write it confirms is one row in its database, which the tester empties before each phase. A service that answers without storing, or stores twice, does less or other work than the rest. They are shown, but get no medal and no highlight.",
            string.Empty,
            .. mismatches,
            string.Empty,
        ];
    }

    /// <summary>
    /// A warning that names each run whose monitors didn't sample the whole measured window, and what each missed;
    /// nothing when every run was fully monitored. These runs are shown in the tables, but get no medal and no highlight.
    /// </summary>
    private static IReadOnlyList<string> DescribeIncompleteMonitoring(IReadOnlyList<RunMetrics> runs)
    {
        var incomplete = runs.Where(run => run.HasIncompleteMonitoring).ToList();
        if (incomplete.Count == 0)
        {
            return [];
        }

        var maxGap = Formatting.FormatNumber(MonitorGaps.MaxGapSeconds, 0);
        var gaps = incomplete.SelectMany(run => PrefixWithService(run, run.MonitoringGaps));
        return
        [
            $"**⚠️ Runs with incomplete monitoring:** the service's or the machine's monitor stopped early or took no sample for more than {maxGap} s of the measured window, so their resource averages and peaks cover only part of the run. They are shown, but get no medal and no highlight.",
            string.Empty,
            .. gaps,
            string.Empty,
        ];
    }

    /// <summary>
    /// A warning that names each run measured with other settings, on another machine or by another tester than the
    /// reference group (<see cref="Comparability"/>), and what differs; nothing when every run is in the group. These
    /// runs are shown in the tables, but get no medal and no highlight.
    /// </summary>
    private static IReadOnlyList<string> DescribeOtherSettings(IReadOnlyList<RunMetrics> runs)
    {
        var others = runs.Where(run => !run.IsComparable).ToList();
        if (others.Count == 0)
        {
            return [];
        }

        var differences = others.Select(run => $"- {run.Report.MonitoredProcess.Name}: {string.Join("; ", run.Differences)}");
        return
        [
            "**⚠️ Runs with other settings:** they ran with other events, API duration, workers or warmup, on another machine, or with another build of the tester than the most runs that share all of these (the Test Environment above is theirs). Their numbers don't compare with the others'. They are shown, but get no medal and no highlight.",
            string.Empty,
            .. differences,
            string.Empty,
        ];
    }

    /// <summary>Each of <paramref name="items"/> as a list item, after the run's service: "- go: …".</summary>
    private static IEnumerable<string> PrefixWithService(RunMetrics run, IEnumerable<string> items)
    {
        var name = run.Report.MonitoredProcess.Name;
        return items.Select(item => $"- {name}: {item}");
    }

    private static IEnumerable<string> DescribeErrorCounts(RunMetrics run)
    {
        var name = run.Report.MonitoredProcess.Name;
        var read = run.Report.Results.Phase3Api;
        var write = run.Report.Results.Phase4WriteApi;
        if (RunMetrics.CalculateErrorPercent(read) > RunMetrics.MaxErrorPercent)
        {
            yield return $"{name}: {FormatErrorCount(read)} read API requests failed";
        }

        if (write is not null && RunMetrics.CalculateErrorPercent(write) > RunMetrics.MaxErrorPercent)
        {
            yield return $"{name}: {FormatErrorCount(write)} write API requests failed";
        }
    }

    /// <summary>The failed requests, of how many, and as a percentage: "450 of 1000 (45.00 %)".</summary>
    private static string FormatErrorCount(ApiResults api)
    {
        var failed = Formatting.FormatCount(api.ErrorCount);
        var total = Formatting.FormatCount(api.TotalRequests);
        var percent = RunMetrics.CalculateErrorPercent(api);
        var percentText = Formatting.FormatNumber(percent, 2);
        return $"{failed} of {total} ({percentText} %)";
    }

    private static IEnumerable<string> AbortReasons(RunMetrics run)
    {
        var name = run.Report.MonitoredProcess.Name;
        var read = run.Report.Results.Phase3Api;
        var write = run.Report.Results.Phase4WriteApi;
        if (read.WasAborted)
        {
            yield return $"{name}: read API test aborted ({FormatAbortReason(read)})";
        }

        if (write?.WasAborted == true)
        {
            yield return $"{name}: write API test aborted ({FormatAbortReason(write)})";
        }
    }

    /// <summary>The abort's reason on one line: it comes from k6's error output, which can span several.</summary>
    private static string FormatAbortReason(ApiResults api)
    {
        if (string.IsNullOrWhiteSpace(api.AbortReason))
        {
            return "no reason recorded";
        }

        char[] lineBreaks = ['\r', '\n'];
        var lines = api.AbortReason.Split(lineBreaks, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return string.Join(' ', lines);
    }

    /// <summary>The write API table, of the runs that have a write test; nothing when none has one.</summary>
    private static IReadOnlyList<string> WriteApiLines(IReadOnlyList<RunMetrics> runs)
    {
        var written = runs.Where(HasWriteTest).ToList();
        return written.Count == 0 ? [] : MarkdownTable.Render(Tables.WriteApi, written);
    }

    /// <summary>The warmup table, of the runs whose report recorded the warmup; nothing when none has.</summary>
    private static IReadOnlyList<string> RenderWarmup(IReadOnlyList<RunMetrics> runs)
    {
        var warmedUp = runs.Where(HasWarmup).ToList();
        return warmedUp.Count == 0 ? [] : MarkdownTable.Render(Tables.Warmup, warmedUp);
    }

    private static bool HasWarmup(RunMetrics run) => run.Report.Results.Phase0Warmup is not null;

    private static bool HasWriteTest(RunMetrics run) => run.Report.Results.Phase4WriteApi is not null;

    private static Line ToLine(string text) =>
        // The text in a report is cleaned where it enters (ServiceName when the service is measured, the report loader
        // when a file is read back), and the machine is read line by line: a line break here is a bug.
        Line.Parse(text).OrThrow();
}
