using PerformanceTester.Reporting;

namespace PerformanceTester.Orchestration.Tests.Summaries;

/// <summary>
/// Reports to summarise, as the test builds them before their summary: the event test from 5.12345 s to 10 s (100
/// events), the read API test from 11 s to 41 s (2,999 successful calls).
/// </summary>
internal static class Reports
{
    private static readonly DateTime TestDate = new(2026, 12, 17, 9, 5, 7, DateTimeKind.Utc);

    private static readonly CpuInfo Cpu = new() { Model = "Test CPU", LogicalProcessors = 8, PhysicalProcessors = 4 };
    private static readonly RamInfo Ram = new() { TotalGb = 16 };
    private static readonly SystemInfo Machine = new() { Os = "Linux", OsRelease = "6.18", OsVersion = "#1", Cpu = Cpu, Ram = Ram, Disks = [] };
    private static readonly PhaseTimestamps Phases = new() { Phase1Start = 5.12345, Phase1End = 7.5, Phase2Start = 5.12345, Phase2End = 10, Phase3Start = 11, Phase3End = 41 };
    private static readonly MonitoredProcess Service = new() { Name = "go", Pid = 4242, Port = 8094 };
    private static readonly ReportConfiguration Configuration = new()
    {
        NumEvents = 100,
        ApiDuration = "30s",
        ApiConcurrentWorkers = 1,
        RabbitmqExchange = "referenceservice.comparison",
        ConsumerQueue = "instrument-status-changed",
        ApiEndpoint = "http://localhost:8094/kpi",
        PublishEventType = "com.referenceservice.instrument.status.changed",
        ConsumeEventType = "com.referenceservice.instrumentstatus.kpi.updated",
    };

    private static readonly PublishResults Publish = new() { DurationSeconds = 2.4, ThroughputEventsPerSec = 42 };
    private static readonly ConsumeResults Consume = new() { DurationSeconds = 4.87655, ThroughputEventsPerSec = 50 };
    private static readonly ApiResults Api = new()
    {
        DurationSeconds = 30,
        TotalRequests = 3000,
        ThroughputCallsPerSec = 100,
        SuccessCount = 2999,
        SuccessPercentage = 99.97,
        ErrorCount = 1,
        ErrorPercentage = 0.03,
    };

    private static readonly TestResults Results = new() { Phase1Publish = Publish, Phase2Consume = Consume, Phase3Api = Api };

    /// <summary>
    /// A report with two samples in the event test: events at 0 and 50 events/s, read calls at 100 and 120 calls/s,
    /// the service at 12.5 % then 20 % CPU, the machine at 30 % then 40 %.
    /// </summary>
    public static TestReport WithSamples()
    {
        var first = TestDate.AddSeconds(6);
        var second = TestDate.AddSeconds(7);
        return new TestReport
        {
            TestDate = TestDate,
            TotalRuntimeSeconds = 41,
            PhaseTimestamps = Phases,
            MonitoredProcess = Service,
            System = Machine,
            Configuration = Configuration,
            Results = Results,
            EventsThroughputSamples =
            [
                new ThroughputMetricSample { Timestamp = first, ElapsedSeconds = 6, Rate = 0, CumulativeCount = 0 },
                new ThroughputMetricSample { Timestamp = second, ElapsedSeconds = 7, Rate = 50, CumulativeCount = 50 },
            ],
            ApiThroughputSamples =
            [
                new ThroughputMetricSample { Timestamp = first, ElapsedSeconds = 6, Rate = 100, CumulativeCount = 100 },
                new ThroughputMetricSample { Timestamp = second, ElapsedSeconds = 7, Rate = 120, CumulativeCount = 220 },
            ],
            ProcessResourceSamples =
            [
                new ProcessResourceSample { Timestamp = first, ElapsedSeconds = 6, CpuPercent = 12.5, MemoryRssMb = 40, Threads = 9 },
                new ProcessResourceSample { Timestamp = second, ElapsedSeconds = 7, CpuPercent = 20, MemoryRssMb = 41, Threads = 9 },
            ],
            SystemResourceSamples =
            [
                new SystemResourceSample { Timestamp = first, ElapsedSeconds = 6, CpuPercent = 30, MemoryUsedMb = 8000, MemoryTotalMb = 16000, MemoryPercent = 50 },
                new SystemResourceSample { Timestamp = second, ElapsedSeconds = 7, CpuPercent = 40, MemoryUsedMb = 8100, MemoryTotalMb = 16000, MemoryPercent = 50.625 },
            ],
        };
    }

    /// <summary>
    /// <paramref name="report"/> with the CPU time the service used: <paramref name="eventsCpuSeconds"/> in the event
    /// test, <paramref name="apiCpuSeconds"/> in the read API test.
    /// </summary>
    public static TestReport WithCpuTime(TestReport report, double eventsCpuSeconds, double apiCpuSeconds)
    {
        var consume = report.Results.Phase2Consume with { CpuSeconds = eventsCpuSeconds };
        var api = report.Results.Phase3Api with { CpuSeconds = apiCpuSeconds };
        var results = report.Results with { Phase2Consume = consume, Phase3Api = api };
        return report with { Results = results };
    }

    /// <summary>
    /// <paramref name="report"/> with a write API test from 42 s to 72 s: <paramref name="successfulCalls"/> successful
    /// calls, and <paramref name="cpuSeconds"/> of the service's CPU.
    /// </summary>
    public static TestReport WithWriteTest(TestReport report, int successfulCalls, double cpuSeconds)
    {
        var writeApi = report.Results.Phase3Api with
        {
            TotalRequests = successfulCalls,
            SuccessCount = successfulCalls,
            ErrorCount = 0,
            CpuSeconds = cpuSeconds,
        };
        var results = report.Results with { Phase4WriteApi = writeApi };
        var phases = report.PhaseTimestamps with { Phase4Start = 42, Phase4End = 72 };
        return report with { Results = results, PhaseTimestamps = phases };
    }

    /// <summary><paramref name="report"/> with its service's CPU time counted in steps of <paramref name="stepMs"/>.</summary>
    public static TestReport WithCpuClockStep(TestReport report, double stepMs)
    {
        var process = report.MonitoredProcess with { CpuTimeResolutionMs = stepMs };
        return report with { MonitoredProcess = process };
    }

    /// <summary><paramref name="report"/> with event rates <paramref name="rates"/>, one sample a second from 5.5 s.</summary>
    public static TestReport WithEventRates(TestReport report, params double[] rates)
    {
        IReadOnlyList<ThroughputMetricSample> samples =
        [
            .. rates.Select((rate, index) => new ThroughputMetricSample
            {
                Timestamp = report.TestDate.AddSeconds(index),
                ElapsedSeconds = 5.5 + index,
                Rate = rate,
                CumulativeCount = (int)rate * (index + 1),
            }),
        ];
        return report with { EventsThroughputSamples = samples };
    }

    /// <summary>
    /// <paramref name="report"/> with service CPU samples <paramref name="cpu"/>, one every half second from 5.5 s.
    /// </summary>
    public static TestReport WithServiceCpu(TestReport report, params double[] cpu)
    {
        IReadOnlyList<ProcessResourceSample> samples =
        [
            .. cpu.Select((percent, index) => new ProcessResourceSample
            {
                Timestamp = report.TestDate.AddSeconds(5.5 + (index * 0.5)),
                ElapsedSeconds = 5.5 + (index * 0.5),
                CpuPercent = percent,
                MemoryRssMb = 40,
                Threads = 9,
            }),
        ];
        return report with { ProcessResourceSamples = samples };
    }
}
