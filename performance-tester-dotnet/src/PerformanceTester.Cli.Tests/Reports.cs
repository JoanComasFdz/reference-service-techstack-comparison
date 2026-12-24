using PerformanceTester.Reporting;

namespace PerformanceTester.Cli.Tests;

/// <summary>
/// A test report as a test run returns it.
/// </summary>
internal static class Reports
{
    private static readonly DateTime TestDate = new(2026, 12, 17, 9, 5, 7, DateTimeKind.Utc);
    private static readonly CpuInfo Cpu = new() { Model = "Test CPU", LogicalProcessors = 8, PhysicalProcessors = 4 };
    private static readonly RamInfo Ram = new() { TotalGb = 16 };
    private static readonly SystemInfo Machine = new() { Os = "Linux", OsRelease = "6.18", OsVersion = "#1", Cpu = Cpu, Ram = Ram, Disks = [] };
    private static readonly PhaseTimestamps Phases = new() { Phase1Start = 5, Phase1End = 7.5, Phase2Start = 5, Phase2End = 10, Phase3Start = 11, Phase3End = 41 };
    private static readonly MonitoredProcess Service = new() { Name = "goReferenceService", Pid = 4242, Port = 8094 };
    private static readonly Reporting.ReportConfiguration Configuration = new()
    {
        NumEvents = 12345,
        ApiDuration = "30s",
        ApiConcurrentWorkers = 1,
        RabbitmqExchange = "referenceservice.comparison",
        ConsumerQueue = "instrument-status-changed",
        ApiEndpoint = "http://localhost:8094/kpi",
        PublishEventType = "com.referenceservice.instrument.status.changed",
        ConsumeEventType = "com.referenceservice.instrumentstatus.kpi.updated",
    };

    private static readonly PublishResults Publish = new() { DurationSeconds = 2.34567, ThroughputEventsPerSec = 5262.6789 };
    private static readonly ConsumeResults Consume = new() { DurationSeconds = 4.9, ThroughputEventsPerSec = 2519.4081 };

    /// <summary>The API test's results: 12,000 requests, all but one successful.</summary>
    public static readonly ApiResults Api = new()
    {
        DurationSeconds = 30.0004,
        TotalRequests = 12000,
        ThroughputCallsPerSec = 399.996,
        SuccessCount = 11999,
        SuccessPercentage = 99.9916,
        ErrorCount = 1,
        ErrorPercentage = 0.0083,
    };

    /// <summary>The write API test's results: 6,000 requests, all successful.</summary>
    public static readonly ApiResults WriteApi = new()
    {
        DurationSeconds = 30.0002,
        TotalRequests = 6000,
        ThroughputCallsPerSec = 199.998,
        SuccessCount = 6000,
        SuccessPercentage = 100,
        ErrorCount = 0,
        ErrorPercentage = 0,
    };

    private static readonly TestResults Results = new() { Phase1Publish = Publish, Phase2Consume = Consume, Phase3Api = Api, Phase4WriteApi = WriteApi };

    /// <summary>A measured run: two process samples (peak CPU 20.5%, peak memory 41.26 MB, 9 and 10 threads).</summary>
    public static TestReport BuildMeasured()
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
            ProcessResourceSamples =
            [
                new ProcessResourceSample { Timestamp = first, ElapsedSeconds = 6, CpuPercent = 12.3456, MemoryRssMb = 40.123, Threads = 9 },
                new ProcessResourceSample { Timestamp = second, ElapsedSeconds = 7, CpuPercent = 20.5, MemoryRssMb = 41.26, Threads = 10 },
            ],
        };
    }
}
