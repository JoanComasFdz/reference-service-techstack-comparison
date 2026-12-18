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
    private static readonly TestConfiguration Configuration = new()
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
}
