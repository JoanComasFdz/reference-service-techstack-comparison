using PerformanceTester.Functional;
using PerformanceTester.Reporting.Tests.Files;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Reporting.Tests.Comparisons;

/// <summary>
/// Reports to compare: the report with samples, under another service's name, runtime and CPU.
/// </summary>
internal static class Runs
{
    public static TestReport Of(string service, double runtime, double cpu)
    {
        var report = Reports.WithSamples();
        var process = report.MonitoredProcess with { Name = service };
        IReadOnlyList<ProcessResourceSample> samples = [.. report.ProcessResourceSamples.Select(sample => sample with { CpuPercent = cpu })];
        var consume = report.Results.Phase2Consume with { EventsStored = report.Configuration.NumEvents };
        var results = report.Results with { Phase2Consume = consume };
        return report with { MonitoredProcess = process, TotalRuntimeSeconds = runtime, ProcessResourceSamples = samples, Results = results };
    }

    /// <summary><paramref name="report"/> with <paramref name="stored"/> rows stored in its event test.</summary>
    public static TestReport WithEventsStored(TestReport report, int? stored)
    {
        var consume = report.Results.Phase2Consume with { EventsStored = stored };
        var results = report.Results with { Phase2Consume = consume };
        return report with { Results = results };
    }

    /// <summary><paramref name="report"/>, its write API test with <paramref name="stored"/> rows stored.</summary>
    public static TestReport WithWritesStored(TestReport report, int stored)
    {
        var writeApi = report.Results.Phase4WriteApi! with { RowsStored = stored };
        var results = report.Results with { Phase4WriteApi = writeApi };
        return report with { Results = results };
    }

    /// <summary><paramref name="report"/> with the API response times k6 measured; null for a report that predates them.</summary>
    public static TestReport WithResponseTimes(TestReport report, double? average, double? p95, double? p99)
    {
        var api = report.Results.Phase3Api with { AvgResponseTimeMs = average, P95ResponseTimeMs = p95, P99ResponseTimeMs = p99 };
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
        var first = report.TestDate.AddSeconds(42);
        var second = report.TestDate.AddSeconds(43);
        IReadOnlyList<ThroughputMetricSample> samples =
        [
            new ThroughputMetricSample { Timestamp = first, ElapsedSeconds = 42, Rate = rate, CumulativeCount = requests / 2 },
            new ThroughputMetricSample { Timestamp = second, ElapsedSeconds = 43, Rate = rate, CumulativeCount = requests },
        ];
        return report with { Results = results, WriteApiThroughputSamples = samples };
    }

    /// <summary>
    /// <paramref name="report"/> with one process sample in the event test (6 s) at <paramref name="eventsCpu"/> and
    /// one in the API test (20 s) at <paramref name="apiCpu"/>.
    /// </summary>
    public static TestReport WithPhaseCpu(TestReport report, double eventsCpu, double apiCpu)
    {
        var template = report.ProcessResourceSamples[0];
        var duringEvents = template with { ElapsedSeconds = 6, CpuPercent = eventsCpu };
        var duringApi = template with { ElapsedSeconds = 20, CpuPercent = apiCpu };
        return report with { ProcessResourceSamples = [duringEvents, duringApi] };
    }

    /// <summary>
    /// <paramref name="report"/> with its event test <paramref name="seconds"/> long: it consumed the same events
    /// sooner.
    /// </summary>
    public static TestReport WithEventTestOf(TestReport report, double seconds)
    {
        var end = report.PhaseTimestamps.Phase2Start + seconds;
        var phases = report.PhaseTimestamps with { Phase2End = end };
        return report with { PhaseTimestamps = phases };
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
        return report with { Results = results };
    }

    /// <summary><paramref name="report"/> with a recorded warmup of 78.75 s, its read API part not steady.</summary>
    public static TestReport WithWarmup(TestReport report)
    {
        var warmup = new WarmupResults
        {
            Mode = "until-steady",
            Events = 6000,
            EventsSteady = true,
            EventsSeconds = 13.5,
            ApiCalls = 60000,
            ApiSteady = false,
            ApiSeconds = 45.25,
            WriteApiCalls = 12000,
            WriteApiSteady = true,
            WriteApiSeconds = 20,
        };
        var results = report.Results with { Phase0Warmup = warmup };
        return report with { Results = results };
    }

    /// <summary>
    /// <paramref name="report"/> with event rates <paramref name="rates"/>, one sample a second, and their mean as the
    /// throughput its event test measured.
    /// </summary>
    public static TestReport WithEventRates(TestReport report, params double[] rates)
    {
        IReadOnlyList<ThroughputMetricSample> samples =
        [
            .. rates.Select((rate, index) => new ThroughputMetricSample
            {
                Timestamp = report.TestDate.AddSeconds(index),
                ElapsedSeconds = index,
                Rate = rate,
                CumulativeCount = (int)rate * (index + 1),
            }),
        ];
        var average = rates.Average();
        var consume = report.Results.Phase2Consume with { ThroughputEventsPerSec = average };
        var results = report.Results with { Phase2Consume = consume };
        return report with { EventsThroughputSamples = samples, Results = results };
    }

    /// <summary><paramref name="report"/> with its read API test aborted for <paramref name="reason"/>.</summary>
    public static TestReport Aborted(TestReport report, string reason)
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
