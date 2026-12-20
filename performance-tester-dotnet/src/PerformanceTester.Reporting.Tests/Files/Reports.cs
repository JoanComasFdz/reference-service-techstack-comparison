namespace PerformanceTester.Reporting.Tests.Files;

/// <summary>
/// Test reports to write and read back.
/// </summary>
internal static class Reports
{
    public static readonly DateTime TestDate = new(2026, 12, 17, 9, 5, 7, DateTimeKind.Utc);

    private static readonly CpuInfo Cpu = new() { Model = "Test CPU", LogicalProcessors = 8, PhysicalProcessors = 4 };
    private static readonly RamInfo Ram = new() { TotalGb = 16 };
    private static readonly SystemInfo Machine = new() { Os = "Linux", OsRelease = "6.18", OsVersion = "#1", Cpu = Cpu, Ram = Ram, Disks = [] };
    private static readonly PhaseTimestamps Phases = new() { Phase1Start = 5.12345, Phase1End = 7.5, Phase2Start = 5.12345, Phase2End = 10, Phase3Start = 11, Phase3End = 41 };
    private static readonly MonitoredProcess Service = new() { Name = "go ReferenceService.exe", Pid = 4242, Port = 8094 };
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

    private static readonly PublishResults Publish = new() { DurationSeconds = 2.34567, ThroughputEventsPerSec = 42.6789 };
    private static readonly ConsumeResults Consume = new() { DurationSeconds = 4.9, ThroughputEventsPerSec = 20.4081 };
    private static readonly ApiResults Api = new()
    {
        DurationSeconds = 30.0004,
        TotalRequests = 3000,
        ThroughputCallsPerSec = 99.996,
        SuccessCount = 2999,
        SuccessPercentage = 99.9666,
        ErrorCount = 1,
        ErrorPercentage = 0.0333,
        AvgResponseTimeMs = 0.8156,
        P95ResponseTimeMs = 1.34,
        P99ResponseTimeMs = 2.14,
    };

    private static readonly TestResults Results = new() { Phase1Publish = Publish, Phase2Consume = Consume, Phase3Api = Api };

    /// <summary>A report with two samples in each series.</summary>
    public static TestReport WithSamples()
    {
        var first = TestDate.AddSeconds(6);
        var second = TestDate.AddSeconds(7);
        return new TestReport
        {
            TestDate = TestDate,
            TotalRuntimeSeconds = 41.23456,
            PhaseTimestamps = Phases,
            MonitoredProcess = Service,
            System = Machine,
            Configuration = Configuration,
            Results = Results,
            EventsThroughputSamples =
            [
                new ThroughputMetricSample { Timestamp = first, ElapsedSeconds = 6, Rate = 0, CumulativeCount = 0 },
                new ThroughputMetricSample { Timestamp = second, ElapsedSeconds = 7.00049, Rate = 50.126, CumulativeCount = 50 },
            ],
            ApiThroughputSamples =
            [
                new ThroughputMetricSample { Timestamp = first, ElapsedSeconds = 6, Rate = 100, CumulativeCount = 100 },
                new ThroughputMetricSample { Timestamp = second, ElapsedSeconds = 7, Rate = 120, CumulativeCount = 220 },
            ],
            ProcessResourceSamples =
            [
                new ProcessResourceSample { Timestamp = first, ElapsedSeconds = 6, CpuPercent = 12.3456, MemoryRssMb = 40.123, Threads = 9 },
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
    /// <see cref="WithSamples"/> as its files keep it, every value already rounded, plus the warmup, the write API test
    /// and both containers: a report that reads back equal to itself.
    /// </summary>
    public static TestReport Rounded()
    {
        var report = WithSamples();
        var first = TestDate.AddSeconds(6);
        var second = TestDate.AddSeconds(7);
        var phases = Phases with { Phase1Start = 5.123, Phase2Start = 5.123, Phase4Start = 42, Phase4End = 72.5 };
        var publish = Publish with { DurationSeconds = 2.346, ThroughputEventsPerSec = 42.68 };
        var consume = Consume with { ThroughputEventsPerSec = 20.41 };
        var api = Api with
        {
            DurationSeconds = 30,
            ThroughputCallsPerSec = 100,
            SuccessPercentage = 100,
            ErrorPercentage = 0,
            AvgResponseTimeMs = 0.816,
        };
        var writeApi = api with { TotalRequests = 600, SuccessCount = 600, ErrorCount = 0, ThroughputCallsPerSec = 20 };
        var warmup = new WarmupResults
        {
            Mode = "until-steady",
            Events = 3500,
            EventsSteady = true,
            EventsSeconds = 12.346,
            ApiCalls = 6000,
            ApiSteady = false,
            ApiSeconds = 8.5,
            WriteApiCalls = 2000,
            WriteApiSteady = true,
            WriteApiSeconds = 4,
        };
        var results = new TestResults { Phase0Warmup = warmup, Phase1Publish = publish, Phase2Consume = consume, Phase3Api = api, Phase4WriteApi = writeApi };
        return report with
        {
            TotalRuntimeSeconds = 41.235,
            PhaseTimestamps = phases,
            Results = results,
            EventsThroughputSamples =
            [
                new ThroughputMetricSample { Timestamp = first, ElapsedSeconds = 6, Rate = 0, CumulativeCount = 0 },
                new ThroughputMetricSample { Timestamp = second, ElapsedSeconds = 7, Rate = 50.13, CumulativeCount = 50 },
            ],
            WriteApiThroughputSamples =
            [
                new ThroughputMetricSample { Timestamp = TestDate.AddSeconds(43), ElapsedSeconds = 43, Rate = 300, CumulativeCount = 300 },
            ],
            ProcessResourceSamples =
            [
                new ProcessResourceSample { Timestamp = first, ElapsedSeconds = 6, CpuPercent = 12.35, MemoryRssMb = 40.12, Threads = 9 },
                new ProcessResourceSample { Timestamp = second, ElapsedSeconds = 7, CpuPercent = 20, MemoryRssMb = 41, Threads = 9 },
            ],
            SystemResourceSamples =
            [
                new SystemResourceSample { Timestamp = first, ElapsedSeconds = 6, CpuPercent = 30, MemoryUsedMb = 8000, MemoryTotalMb = 16000, MemoryPercent = 50 },
                new SystemResourceSample { Timestamp = second, ElapsedSeconds = 7, CpuPercent = 40, MemoryUsedMb = 8100, MemoryTotalMb = 16000, MemoryPercent = 50.62 },
            ],
            RabbitMqResourceSamples = [new ContainerResourceSample { Timestamp = first, ElapsedSeconds = 6, CpuPercent = 8.5, MemoryMb = 141.25 }],
            RabbitMqContainerInfo = new ContainerInfo { Name = "rabbit", Id = "3f2a9c1d8e7b" },
            PostgresResourceSamples = [new ContainerResourceSample { Timestamp = second, ElapsedSeconds = 7, CpuPercent = 2.5, MemoryMb = 60.13 }],
            PostgresContainerInfo = new ContainerInfo { Name = "postgres", Id = "9b8a7c6d5e4f" },
        };
    }
}
