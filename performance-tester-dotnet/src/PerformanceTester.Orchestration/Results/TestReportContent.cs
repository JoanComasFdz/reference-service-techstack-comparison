using System.Reflection;
using PerformanceTester.ApiLoadTesting;
using PerformanceTester.DockerMonitoring;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.EventConsuming;
using PerformanceTester.EventPublishing;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Messaging;
using PerformanceTester.Infrastructure.Time;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Orchestration.Run;
using PerformanceTester.Orchestration.ValueObjects;
using PerformanceTester.Orchestration.Warmup;
using PerformanceTester.ProcessMonitoring;
using PerformanceTester.Reporting;
using PerformanceTester.SystemMonitoring;

namespace PerformanceTester.Orchestration.Results;

/// <summary>
/// The report's content, from what the run measured and the samples the monitors collected, with the figures the
/// comparison ranks computed once from them (<see cref="RunSummaries"/>), and how completely each monitor sampled the
/// run (<see cref="Coverage"/>). Times become seconds since the run started.
/// </summary>
internal static class TestReportContent
{
    private const int ShortContainerIdLength = 12;

    /// <summary>
    /// The report for <paramref name="run"/>.
    /// </summary>
    public static TestReport Build(
        RunResult run,
        TestConfiguration config,
        IReadOnlyCollection<ProcessMetrics> processMetrics,
        IReadOnlyCollection<SystemMetrics> systemMetrics,
        IReadOnlyCollection<DockerMetrics> rabbitMqMetrics,
        IReadOnlyCollection<DockerMetrics> postgresMetrics,
        Machine machine)
    {
        var start = run.TestStartTime;
        var totalDuration = run.TestEndTime - start;
        var phaseTimestamps = ToPhaseTimestamps(run);
        var monitoredProcess = ToMonitoredProcess(run, config, processMetrics);
        var configuration = ToReportConfiguration(config);
        var results = ToTestResults(run, config);
        var systemInfo = ToSystemInfo(machine);
        var rabbitMqName = config.Containers.RabbitMqName.ToContainerName();
        var postgresName = config.Containers.PostgresName.ToContainerName();
        var measured = new TestReport
        {
            TestDate = start,
            TotalRuntimeSeconds = totalDuration.TotalSeconds,
            PhaseTimestamps = phaseTimestamps,
            MonitoredProcess = monitoredProcess,
            System = systemInfo,
            Configuration = configuration,
            TesterVersion = TesterVersion.Current,
            Results = results,
            EventsThroughputSamples = run.EventTest.ThroughputSamples.Select(sample => ToEventSample(sample, start)).ToList(),
            ApiThroughputSamples = run.ApiTest.Result.ThroughputSamples.Select(sample => ToApiSample(sample, start)).ToList(),
            WriteApiThroughputSamples = run.WriteApiTest.Api.Result.ThroughputSamples.Select(sample => ToApiSample(sample, start)).ToList(),
            ProcessResourceSamples = processMetrics.Select(metrics => ToProcessSample(metrics, start)).ToList(),
            SystemResourceSamples = systemMetrics.Select(metrics => ToSystemSample(metrics, start)).ToList(),
            RabbitMqResourceSamples = rabbitMqMetrics.Select(metrics => ToContainerSample(metrics, start)).ToList(),
            PostgresResourceSamples = postgresMetrics.Select(metrics => ToContainerSample(metrics, start)).ToList(),
            RabbitMqContainerInfo = ToContainerInfo(rabbitMqName, rabbitMqMetrics),
            PostgresContainerInfo = ToContainerInfo(postgresName, postgresMetrics),
        };
        var stops = run.Samples.Stops;
        var rabbitMqStop = stops.FindContainerStop(config.Containers.RabbitMq);
        var postgresStop = stops.FindContainerStop(config.Containers.Postgres);
        var stopReasons = new MonitorStopReasons(stops.Service, stops.System, rabbitMqStop, postgresStop);
        return ReportSummaries.Complete(measured, stopReasons);
    }

    /// <summary>
    /// The share of <paramref name="part"/> in <paramref name="total"/>, in percent; zero when there is no total.
    /// </summary>
    public static double CalculatePercentage(int part, int total) => total > 0 ? part * 100.0 / total : 0;

    /// <summary>
    /// When the publisher (phase 1), the consumer (phase 2), the API test (phase 3) and the write API test (phase 4) ran,
    /// in seconds since the run started. Publishing and consuming start together; publishing ends after its own duration.
    /// </summary>
    private static PhaseTimestamps ToPhaseTimestamps(RunResult run)
    {
        var start = run.TestStartTime;
        var eventTestStart = (run.EventTest.Start - start).TotalSeconds;
        return new PhaseTimestamps
        {
            Phase1Start = eventTestStart,
            Phase1End = eventTestStart + run.EventTest.PublishMetrics.Duration.TotalSeconds,
            Phase2Start = eventTestStart,
            Phase2End = (run.EventTest.End - start).TotalSeconds,
            Phase3Start = (run.ApiTest.Start - start).TotalSeconds,
            Phase3End = (run.ApiTest.End - start).TotalSeconds,
            Phase4Start = (run.WriteApiTest.Api.Start - start).TotalSeconds,
            Phase4End = (run.WriteApiTest.Api.End - start).TotalSeconds,
        };
    }

    /// <summary>
    /// The service: its name from the first process sample ("unknown" without one), its PID and port, and the step its
    /// CPU time was counted in.
    /// </summary>
    private static MonitoredProcess ToMonitoredProcess(RunResult run, TestConfiguration config, IReadOnlyCollection<ProcessMetrics> processMetrics)
    {
        var name = processMetrics.FirstOrDefault()?.ProcessName.Value ?? "unknown";
        return new MonitoredProcess
        {
            Name = name,
            Pid = run.ServiceProcessId.Value,
            Port = config.ServicePort.Value,
            CpuTimeResolutionMs = ProcessMonitor.CpuTimeResolution.TotalMilliseconds,
        };
    }

    private static ReportConfiguration ToReportConfiguration(TestConfiguration config)
    {
        var apiDuration = DurationText.Format(config.Api.Duration);
        return new ReportConfiguration
        {
            NumEvents = config.EventCount.Value,
            ApiDuration = apiDuration,
            ApiConcurrentWorkers = config.Api.Workers,
            WarmupEvents = config.WarmupEventCount.Value,
            WarmupApiCalls = config.WarmupApiCallCount.Value,
            RabbitmqExchange = config.Profile.Exchange.Value,
            ConsumerQueue = EventConsumer.DefaultQueueName,
            ApiEndpoint = config.ReadCall.Url.Value,
            WriteApiEndpoint = config.WriteCall.Url.Value,
            PublishEventType = config.Profile.Published.RoutingKey.Value,
            ConsumeEventType = config.Profile.Replies.Value,
        };
    }

    private static TestResults ToTestResults(RunResult run, TestConfiguration config)
    {
        var publish = new PublishResults
        {
            DurationSeconds = run.EventTest.PublishMetrics.Duration.TotalSeconds,
            ThroughputEventsPerSec = run.EventTest.PublishMetrics.EventsPerSecond.Value,
        };
        var consumeDuration = run.EventTest.End - run.EventTest.Start;
        var consume = new ConsumeResults
        {
            DurationSeconds = consumeDuration.TotalSeconds,
            ThroughputEventsPerSec = config.EventCount.Value / consumeDuration.TotalSeconds,
            EventsStored = run.EventTest.StoredRows.Value,
            CpuSeconds = run.EventTest.CpuTime.TotalSeconds,
        };
        var api = ToApiResults(run.ApiTest);
        var writeApi = ToApiResults(run.WriteApiTest.Api) with { RowsStored = run.WriteApiTest.StoredRows.Value };
        return new TestResults
        {
            Phase0Warmup = ToWarmupResults(run.Warmup, config.WarmupMode),
            Phase1Publish = publish,
            Phase2Consume = consume,
            Phase3Api = api,
            Phase4WriteApi = writeApi,
        };
    }

    private static WarmupResults ToWarmupResults(WarmupOutput warmup, WarmupMode mode)
    {
        var eventsLost = WarmupCost.Calculate(warmup.Events.Batches);
        var apiLost = WarmupCost.Calculate(warmup.ApiCalls.Batches);
        var writeApiLost = WarmupCost.Calculate(warmup.WriteApiCalls.Batches);
        return new WarmupResults
        {
            Mode = mode is WarmupMode.Fixed ? "fixed" : "until-steady",
            Events = warmup.Events.Count,
            EventsSteady = warmup.Events.Steady,
            EventsSeconds = warmup.Events.Duration.TotalSeconds,
            ApiCalls = warmup.ApiCalls.Count,
            ApiSteady = warmup.ApiCalls.Steady,
            ApiSeconds = warmup.ApiCalls.Duration.TotalSeconds,
            WriteApiCalls = warmup.WriteApiCalls.Count,
            WriteApiSteady = warmup.WriteApiCalls.Steady,
            WriteApiSeconds = warmup.WriteApiCalls.Duration.TotalSeconds,
            EventsLostSeconds = ToLostSeconds(eventsLost),
            EventsLostMarginSeconds = ToMarginSeconds(eventsLost),
            EventsBatches = ToBatchResults(warmup.Events),
            ApiLostSeconds = ToLostSeconds(apiLost),
            ApiLostMarginSeconds = ToMarginSeconds(apiLost),
            ApiBatches = ToBatchResults(warmup.ApiCalls),
            WriteApiLostSeconds = ToLostSeconds(writeApiLost),
            WriteApiLostMarginSeconds = ToMarginSeconds(writeApiLost),
            WriteApiBatches = ToBatchResults(warmup.WriteApiCalls),
        };
    }

    private static double? ToLostSeconds(Option<WarmupCost> cost) =>
        cost.Match<double?>(some => some.Value.LostSeconds, _ => null);

    private static double? ToMarginSeconds(Option<WarmupCost> cost) =>
        cost.Match<double?>(some => some.Value.MarginSeconds, _ => null);

    private static IReadOnlyList<WarmupBatchResult> ToBatchResults(WarmupAmount amount) =>
        [.. amount.Batches.Select(batch => new WarmupBatchResult { Units = batch.Size, Seconds = batch.Took.TotalSeconds })];

    private static ApiResults ToApiResults(ApiTestOutput output)
    {
        var result = output.Result;
        var total = result.TotalRequests.Value;
        var failed = result.FailedRequests.Value;
        var successes = total - failed;
        var successPercentage = CalculatePercentage(successes, total);
        var errorPercentage = CalculatePercentage(failed, total);
        var abortReason = result.Outcome.Match<string?>(completed => null, aborted => aborted.Reason);
        return new ApiResults
        {
            DurationSeconds = result.TotalDuration.TotalSeconds,
            TotalRequests = total,
            ThroughputCallsPerSec = result.RequestsPerSecond.Value,
            SuccessCount = successes,
            SuccessPercentage = successPercentage,
            ErrorCount = failed,
            ErrorPercentage = errorPercentage,
            AvgResponseTimeMs = result.AverageRequestDurationMs.Value,
            P95ResponseTimeMs = result.P95RequestDurationMs.Value,
            P99ResponseTimeMs = result.P99RequestDurationMs.Value,
            P95MarginMs = result.P95MarginMs.Select(margin => margin.Value).ToNullable(),
            P99MarginMs = result.P99MarginMs.Select(margin => margin.Value).ToNullable(),
            WasAborted = result.Outcome is ApiLoadTestOutcome.Aborted,
            AbortReason = abortReason,
            CpuSeconds = output.CpuTime.TotalSeconds,
            UnreadableK6Lines = result.UnreadableLines.Value,
        };
    }

    private static ThroughputMetricSample ToEventSample(EventThroughputSample sample, DateTime start) => new()
    {
        Timestamp = sample.Timestamp.UtcDateTime,
        ElapsedSeconds = (sample.Timestamp - start).TotalSeconds,
        Rate = sample.ThroughputEventsPerSecond.Value,
        CumulativeCount = sample.CumulativeEventCount.Value,
    };

    private static ThroughputMetricSample ToApiSample(ApiThroughputSample sample, DateTime start) => new()
    {
        Timestamp = sample.Timestamp.UtcDateTime,
        ElapsedSeconds = (sample.Timestamp - start).TotalSeconds,
        Rate = sample.RequestsPerSecond.Value,
        CumulativeCount = sample.CumulativeRequestCount.Value,
    };

    private static ProcessResourceSample ToProcessSample(ProcessMetrics metrics, DateTime start) => new()
    {
        Timestamp = metrics.Timestamp.UtcDateTime,
        ElapsedSeconds = (metrics.Timestamp - start).TotalSeconds,
        CpuPercent = metrics.CpuPercent.Value,
        MemoryRssMb = metrics.MemoryMB.Value,
        Threads = metrics.ThreadCount.Value,
    };

    private static SystemResourceSample ToSystemSample(SystemMetrics metrics, DateTime start) => new()
    {
        Timestamp = metrics.Timestamp.UtcDateTime,
        ElapsedSeconds = (metrics.Timestamp - start).TotalSeconds,
        CpuPercent = metrics.CpuPercent.Value,
        MemoryUsedMb = metrics.MemoryUsed.Value,
        MemoryTotalMb = metrics.MemoryTotal.Value,
        MemoryPercent = metrics.MemoryPercent.Value,
    };

    private static ContainerResourceSample ToContainerSample(DockerMetrics metrics, DateTime start) => new()
    {
        Timestamp = metrics.Timestamp.UtcDateTime,
        ElapsedSeconds = (metrics.Timestamp - start).TotalSeconds,
        CpuPercent = metrics.CpuPercent.Value,
        MemoryMb = metrics.MemoryMB.Value,
    };

    /// <summary>
    /// The monitored container: the name it was monitored by, and the short Docker id (as <c>docker ps</c> shows it)
    /// its samples carry; "unknown" when it gave no sample.
    /// </summary>
    private static ContainerInfo ToContainerInfo(ContainerName containerName, IReadOnlyCollection<DockerMetrics> metrics)
    {
        var id = metrics.FirstOrDefault()?.ContainerId.Value;
        var shortId = id is null ? "unknown" : id[..Math.Min(ShortContainerIdLength, id.Length)];
        return new ContainerInfo
        {
            Name = containerName.Value,
            Id = shortId,
        };
    }

    /// <summary>The machine, as the report's main file writes it.</summary>
    private static SystemInfo ToSystemInfo(Machine machine) => new()
    {
        Os = machine.Os,
        OsRelease = machine.OsRelease,
        OsVersion = machine.OsVersion,
        WslVersion = machine.WslVersion.ToNullable(),
        Cpu = ToCpuInfo(machine.Cpu),
        Ram = machine.Ram.Select(ToRamInfo).ToNullable(),
        RamSource = ToHardwareSource(machine.RamSource),
        Disks = machine.Disks.Select(ToDiskInfo).ToList(),
        DisksSource = ToHardwareSource(machine.DisksSource),
    };

    private static Reporting.HardwareSource ToHardwareSource(SystemMonitoring.HardwareSource source) => source switch
    {
        SystemMonitoring.HardwareSource.ThisMachine => Reporting.HardwareSource.ThisMachine,
        SystemMonitoring.HardwareSource.WindowsHost => Reporting.HardwareSource.WindowsHost,
        SystemMonitoring.HardwareSource.Wsl => Reporting.HardwareSource.Wsl,
        _ => throw new ArgumentOutOfRangeException(nameof(source), source, "Unknown hardware source."),
    };

    private static CpuInfo ToCpuInfo(MachineCpu cpu) => new()
    {
        Model = cpu.Model,
        LogicalProcessors = cpu.LogicalProcessors,
        PhysicalProcessors = cpu.PhysicalProcessors,
        SpeedMhz = cpu.SpeedMhz.ToNullable(),
    };

    private static RamInfo ToRamInfo(MachineRam ram) => new()
    {
        TotalGb = ram.TotalGb,
        Speed = ram.Speed.ToNullable(),
        Type = ram.Type.ToNullable(),
        Manufacturer = ram.Manufacturer.ToNullable(),
    };

    private static DiskInfo ToDiskInfo(MachineDisk disk) => new()
    {
        Name = disk.Name,
        Size = disk.Size,
        Type = disk.Type,
        Model = disk.Model.ToNullable(),
    };
}
