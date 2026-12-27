using PerformanceTester.Reporting.Summaries;

namespace PerformanceTester.Reporting.IntegrationTests.Builders;

/// <summary>
/// The fixed reports the golden files are written from. Every field the report files hold is set, already rounded as
/// the files keep it, so a report read back from them equals the one written; the summary is the one the test computes
/// from them (<see cref="RunSummaries"/>).
/// </summary>
internal static class GoldenReports
{
    private static readonly DateTime TestDate = new(2026, 12, 17, 9, 5, 7, DateTimeKind.Utc);

    private static readonly SystemInfo Machine = new()
    {
        Os = "Linux",
        OsRelease = "6.6.87.2-microsoft-standard-WSL2",
        OsVersion = "#1 SMP PREEMPT_DYNAMIC Thu Jun  5 18:30:46 UTC 2025",
        WslVersion = "WSL2",
        Cpu = new CpuInfo { Model = "Intel(R) Core(TM) Ultra 7 255H", LogicalProcessors = 16, PhysicalProcessors = 1, SpeedMhz = 3686.4 },
        Ram = new RamInfo { TotalGb = 15.31 },
        RamSource = HardwareSource.Wsl,
        Disks = [new DiskInfo { Name = "sdd", Size = "1.0T", Type = "SSD", Model = "Virtual Disk" }],
        DisksSource = HardwareSource.Wsl,
    };

    private static readonly PhaseTimestamps Phases = new()
    {
        Phase1Start = 5,
        Phase1End = 5.5,
        Phase2Start = 5.5,
        Phase2End = 9.5,
        Phase3Start = 10,
        Phase3End = 40.123,
        Phase4Start = 41,
        Phase4End = 71,
    };

    private static readonly ReportConfiguration Configuration = new()
    {
        NumEvents = 1000,
        ApiDuration = "30s",
        ApiConcurrentWorkers = 1,
        RabbitmqExchange = "referenceservice.comparison",
        ConsumerQueue = "service-tester",
        ApiEndpoint = "http://localhost:8094/kpi",
        PublishEventType = "instrument.status.changed",
        ConsumeEventType = "instrumentstatus.kpi.updated",
    };

    private static readonly WarmupResults Warmup = new()
    {
        Mode = "until-steady",
        Events = 3500,
        EventsSteady = true,
        EventsSeconds = 12.346,
        ApiCalls = 6000,
        ApiSteady = true,
        ApiSeconds = 8.5,
        WriteApiCalls = 2000,
        WriteApiSteady = true,
        WriteApiSeconds = 4,
        EventsLostSeconds = 0.25,
        EventsLostMarginSeconds = 0.3,
        EventsBatches = BuildBatches(500, 2.5, 1.7, 1.6, 1.646, 1.6, 1.65, 1.65),
        ApiLostSeconds = 0.1,
        ApiLostMarginSeconds = 0.2,
        ApiBatches = BuildBatches(1000, 2, 1.3, 1.3, 1.3, 1.3, 1.3),
        WriteApiLostSeconds = 0.05,
        WriteApiLostMarginSeconds = 0.1,
        WriteApiBatches = BuildBatches(1000, 2, 2),
    };

    private static IReadOnlyList<WarmupBatchResult> BuildBatches(int units, params double[] seconds) =>
        [.. seconds.Select(took => new WarmupBatchResult { Units = units, Seconds = took })];

    private static readonly ApiResults Api = new()
    {
        DurationSeconds = 30.123,
        TotalRequests = 30000,
        ThroughputCallsPerSec = 995.92,
        SuccessCount = 29970,
        SuccessPercentage = 99.9,
        ErrorCount = 30,
        ErrorPercentage = 0.1,
        AvgResponseTimeMs = 0.816,
        P95ResponseTimeMs = 1.345,
        P99ResponseTimeMs = 2.14,
        CpuSeconds = 13.706,
        UnreadableK6Lines = 0,
    };

    private static readonly ApiResults WriteApi = new()
    {
        DurationSeconds = 30,
        TotalRequests = 9000,
        ThroughputCallsPerSec = 299.99,
        SuccessCount = 9000,
        SuccessPercentage = 100,
        ErrorCount = 0,
        ErrorPercentage = 0,
        AvgResponseTimeMs = 3.25,
        P95ResponseTimeMs = 6.5,
        P99ResponseTimeMs = 9.75,
        CpuSeconds = 18,
        UnreadableK6Lines = 1,
    };

    private static readonly TestResults Results = new()
    {
        Phase0Warmup = Warmup,
        Phase1Publish = new PublishResults { DurationSeconds = 0.5, ThroughputEventsPerSec = 2001.96 },
        Phase2Consume = new ConsumeResults { DurationSeconds = 4.0, ThroughputEventsPerSec = 250.0, CpuSeconds = 4.494 },
        Phase3Api = Api,
        Phase4WriteApi = WriteApi,
    };

    /// <summary>
    /// One run of the Go service with every phase, the warmup and both containers. The first resource samples come
    /// before the event test starts, so they are written but not summarised.
    /// </summary>
    public static TestReport BuildOneRun()
    {
        var measured = BuildMeasured();
        return Summarise(measured);
    }

    /// <summary>
    /// <see cref="BuildOneRun"/> as a tester from before the CPU times (and their clock's step), the hardware sources, the unreadable k6 lines, the warmup's batches and time lost, and the summary wrote it: the legacy report files hold
    /// this.
    /// </summary>
    public static TestReport BuildLegacyOneRun()
    {
        var measured = BuildMeasured();
        var consume = measured.Results.Phase2Consume with { CpuSeconds = null };
        var api = measured.Results.Phase3Api with { CpuSeconds = null, UnreadableK6Lines = null };
        var writeApi = measured.Results.Phase4WriteApi! with { CpuSeconds = null, UnreadableK6Lines = null };
        var warmup = measured.Results.Phase0Warmup! with
        {
            ApiSteady = false, // as the checked-in legacy file has it
            EventsLostSeconds = null,
            EventsLostMarginSeconds = null,
            EventsBatches = null,
            ApiLostSeconds = null,
            ApiLostMarginSeconds = null,
            ApiBatches = null,
            WriteApiLostSeconds = null,
            WriteApiLostMarginSeconds = null,
            WriteApiBatches = null,
        };
        var results = measured.Results with { Phase0Warmup = warmup, Phase2Consume = consume, Phase3Api = api, Phase4WriteApi = writeApi };
        var process = measured.MonitoredProcess with { CpuTimeResolutionMs = null };
        var system = measured.System with { RamSource = null, DisksSource = null };
        return measured with { MonitoredProcess = process, System = system, Results = results };
    }

    private static TestReport BuildMeasured() => new()
    {
        TestDate = TestDate,
        TotalRuntimeSeconds = 72.346,
        PhaseTimestamps = Phases,
        MonitoredProcess = new MonitoredProcess { Name = "goReferenceService", Pid = 4242, Port = 8094, CpuTimeResolutionMs = 10 },
        System = Machine,
        Configuration = Configuration,
        Results = Results,
        EventsThroughputSamples =
        [
            BuildThroughputSample(6, 0, 0),
            BuildThroughputSample(6.5, 240.13, 120),
            BuildThroughputSample(7, 260.5, 250),
            BuildThroughputSample(7.5, 250, 375),
        ],
        ApiThroughputSamples =
        [
            BuildThroughputSample(11, 980.4, 980),
            BuildThroughputSample(12, 1010.25, 1990),
            BuildThroughputSample(13, 995, 2985),
        ],
        WriteApiThroughputSamples =
        [
            BuildThroughputSample(42, 295.5, 295),
            BuildThroughputSample(43, 305.12, 600),
        ],
        ProcessResourceSamples =
        [
            new ProcessResourceSample { Timestamp = ToTestTime(2), ElapsedSeconds = 2, CpuPercent = 0, MemoryRssMb = 38.5, Threads = 9 },
            new ProcessResourceSample { Timestamp = ToTestTime(6), ElapsedSeconds = 6, CpuPercent = 112.35, MemoryRssMb = 40.12, Threads = 12 },
            new ProcessResourceSample { Timestamp = ToTestTime(12), ElapsedSeconds = 12, CpuPercent = 45.5, MemoryRssMb = 52.75, Threads = 14 },
            new ProcessResourceSample { Timestamp = ToTestTime(42), ElapsedSeconds = 42, CpuPercent = 60, MemoryRssMb = 55, Threads = 14 },
        ],
        SystemResourceSamples =
        [
            new SystemResourceSample { Timestamp = ToTestTime(6), ElapsedSeconds = 6, CpuPercent = 30, MemoryUsedMb = 8000.12, MemoryTotalMb = 15677.44, MemoryPercent = 51.03 },
            new SystemResourceSample { Timestamp = ToTestTime(8.5), ElapsedSeconds = 8.5, CpuPercent = 42.13, MemoryUsedMb = 8100, MemoryTotalMb = 15677.44, MemoryPercent = 51.67 },
            new SystemResourceSample { Timestamp = ToTestTime(11), ElapsedSeconds = 11, CpuPercent = 35, MemoryUsedMb = 8050, MemoryTotalMb = 15677.44, MemoryPercent = 51.35 },
        ],
        RabbitMqResourceSamples =
        [
            BuildContainerSample(6, 8.5, 141.25),
            BuildContainerSample(9, 12.35, 142.5),
        ],
        RabbitMqContainerInfo = new ContainerInfo { Name = "performancetest-rabbitmq", Id = "3f2a9c1d8e7b" },
        PostgresResourceSamples =
        [
            BuildContainerSample(6, 2.5, 60.13),
            BuildContainerSample(9, 4.75, 61),
        ],
        PostgresContainerInfo = new ContainerInfo { Name = "performancetest-postgres", Id = "9b8a7c6d5e4f" },
    };

    /// <summary>
    /// Three runs to compare: the Go run, a Rust run a minute later at 80 % of its rates and counts and 125 % of its
    /// CPU and memory, and a Java run a minute after that at 60 % and about 167 %, whose API test was aborted and whose
    /// read warmup wasn't steady.
    /// </summary>
    public static IReadOnlyList<TestReport> BuildThreeRuns()
    {
        var go = BuildMeasured();
        var rust = MakeSlower(go, "rustReferenceService", 8093, minutesLater: 1, factor: 0.8);
        var java = MakeSlower(go, "java21ReferenceService", 8081, minutesLater: 2, factor: 0.6);
        var abortedApi = java.Results.Phase3Api with { WasAborted = true, AbortReason = "Aborting: 5 consecutive failures detected" };
        // Its read warmup also stopped at its limit before it was steady: a count marked !, a time lost not ranked.
        var unsteadyWarmup = java.Results.Phase0Warmup! with { ApiSteady = false };
        var javaResults = java.Results with { Phase3Api = abortedApi, Phase0Warmup = unsteadyWarmup };
        var abortedJava = java with { Results = javaResults };
        return [Summarise(go), Summarise(rust), Summarise(abortedJava)];
    }

    /// <summary><paramref name="report"/> with the summary the test stores for it.</summary>
    private static TestReport Summarise(TestReport report)
    {
        var summary = RunSummaries.Summarize(report);
        return report with { Summary = summary };
    }

    private static TestReport MakeSlower(TestReport report, string name, int port, int minutesLater, double factor)
    {
        var results = report.Results;
        var consume = results.Phase2Consume with
        {
            ThroughputEventsPerSec = results.Phase2Consume.ThroughputEventsPerSec * factor,
            CpuSeconds = results.Phase2Consume.CpuSeconds / factor,
        };
        var totalRequests = (int)(results.Phase3Api.TotalRequests * factor);
        var errors = (int)(results.Phase3Api.ErrorCount * factor);
        var api = results.Phase3Api with
        {
            TotalRequests = totalRequests,
            SuccessCount = totalRequests - errors,
            ErrorCount = errors,
            ThroughputCallsPerSec = results.Phase3Api.ThroughputCallsPerSec * factor,
            CpuSeconds = results.Phase3Api.CpuSeconds / factor,
        };
        // A slower runtime also loses more of its warmup: the square of the factor, so only the slowest wins less.
        var warmupFactor = factor * factor;
        var warmup = results.Phase0Warmup! with
        {
            EventsLostSeconds = results.Phase0Warmup.EventsLostSeconds / warmupFactor,
            ApiLostSeconds = results.Phase0Warmup.ApiLostSeconds / warmupFactor,
            WriteApiLostSeconds = results.Phase0Warmup.WriteApiLostSeconds / warmupFactor,
        };
        var writeApi = results.Phase4WriteApi! with { CpuSeconds = results.Phase4WriteApi.CpuSeconds / factor };
        var slowerResults = results with { Phase0Warmup = warmup, Phase2Consume = consume, Phase3Api = api, Phase4WriteApi = writeApi };
        var process = report.MonitoredProcess with { Name = name, Port = port };
        var events = report.EventsThroughputSamples.Select(sample => ScaleSample(sample, factor)).ToArray();
        var apiSamples = report.ApiThroughputSamples.Select(sample => ScaleSample(sample, factor)).ToArray();
        var resources = report.ProcessResourceSamples
            .Select(sample => sample with { CpuPercent = sample.CpuPercent / factor, MemoryRssMb = sample.MemoryRssMb / factor })
            .ToArray();
        return report with
        {
            TestDate = report.TestDate.AddMinutes(minutesLater),
            MonitoredProcess = process,
            Results = slowerResults,
            EventsThroughputSamples = events,
            ApiThroughputSamples = apiSamples,
            ProcessResourceSamples = resources,
        };
    }

    private static ThroughputMetricSample ScaleSample(ThroughputMetricSample sample, double factor) => sample with
    {
        Rate = sample.Rate * factor,
        CumulativeCount = (int)(sample.CumulativeCount * factor),
    };

    private static DateTime ToTestTime(double elapsedSeconds) => TestDate.AddSeconds(elapsedSeconds);

    private static ThroughputMetricSample BuildThroughputSample(double elapsedSeconds, double rate, int cumulativeCount) => new()
    {
        Timestamp = ToTestTime(elapsedSeconds),
        ElapsedSeconds = elapsedSeconds,
        Rate = rate,
        CumulativeCount = cumulativeCount,
    };

    private static ContainerResourceSample BuildContainerSample(double elapsedSeconds, double cpuPercent, double memoryMb) => new()
    {
        Timestamp = ToTestTime(elapsedSeconds),
        ElapsedSeconds = elapsedSeconds,
        CpuPercent = cpuPercent,
        MemoryMb = memoryMb,
    };
}
