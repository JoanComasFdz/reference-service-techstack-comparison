using PerformanceTester.ApiLoadTesting;
using PerformanceTester.ApiLoadTesting.ValueObjects;
using PerformanceTester.DockerMonitoring;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.EventConsuming;
using PerformanceTester.EventPublishing;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Orchestration.Results;
using PerformanceTester.Orchestration.Run;
using PerformanceTester.Orchestration.ValueObjects;
using PerformanceTester.ProcessMonitoring;
using PerformanceTester.Reporting;
using PerformanceTester.Reporting.ValueObjects;
using PerformanceTester.Setup.ValueObjects;
using PerformanceTester.SystemMonitoring;

namespace PerformanceTester.Orchestration.Tests.Results;

public sealed class TestReportContentTests
{
    private static readonly DateTime Start = new(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc);

    private static readonly MachineCpu Cpu = new() { Model = "Test CPU", LogicalProcessors = 8, PhysicalProcessors = 4, SpeedMhz = 3686.4 };

    private static readonly MachineRam Ram = new() { TotalGb = 16, Speed = "5200 MHz", Type = "DDR5", Manufacturer = "Samsung" };

    private static readonly MachineDisk Disk = new() { Name = "Samsung SSD 990 PRO 2TB", Size = "1.9T", Type = "SSD (NVMe)", Model = "Samsung SSD 990 PRO 2TB" };

    private static readonly Machine Machine = new()
    {
        Os = "Linux",
        OsRelease = "Ubuntu 24.04.5 LTS",
        OsVersion = "Unix 6.6.87.2",
        WslVersion = "WSL2",
        Cpu = Cpu,
        Ram = new Option<MachineRam>.Some(Ram),
        RamSource = SystemMonitoring.HardwareSource.WindowsHost,
        Disks = [Disk],
        DisksSource = SystemMonitoring.HardwareSource.WindowsHost,
    };

    private static TestConfiguration BuildConfig()
    {
        var eventCount = EventCount.Parse(1000).OrThrow();
        var apiDuration = LoadDuration.Parse(TimeSpan.FromSeconds(90)).OrThrow();
        var workers = VirtualUsers.Parse(2).OrThrow();
        var port = Port.Parse(8094).OrThrow();
        var warmupEvents = WarmupEventsCount.Parse(50).OrThrow();
        var warmupCalls = WarmupApiCallsCount.Parse(10).OrThrow();
        var database = DatabaseName.Parse("go_db").OrThrow();
        var folder = ResultsOutputFolder.Parse("results").OrThrow();
        var rabbitMq = RabbitMqContainerName.Parse("performancetest-rabbitmq").OrThrow();
        var postgres = PostgresContainerName.Parse("performancetest-postgres").OrThrow();
        var timeout = InactivityTimeout.Parse("120s").OrThrow();
        var warmupTimeout = InactivityTimeout.Parse("30s").OrThrow();
        var limit = ConsecutiveFailureLimit.Parse(3).OrThrow();
        var api = new ApiSettings(apiDuration, workers, limit);
        var containers = new MonitoredContainers(rabbitMq, postgres);
        return new TestConfiguration(eventCount, api, port, warmupEvents, warmupCalls, database, folder, containers, timeout, warmupTimeout, ServiceProfile.Reference);
    }

    private static ApiLoadTestResult BuildApiResult(
        int totalRequests,
        TimeSpan duration,
        int failedRequests,
        (double Average, double P95, double P99) responseTimesMs,
        double requestsPerSecond,
        ApiLoadTestOutcome outcome)
    {
        var requests = RequestCount.Parse(totalRequests).OrThrow();
        var failed = RequestCount.Parse(failedRequests).OrThrow();
        var average = ResponseTimeMs.Parse(responseTimesMs.Average).OrThrow();
        var p95 = ResponseTimeMs.Parse(responseTimesMs.P95).OrThrow();
        var p99 = ResponseTimeMs.Parse(responseTimesMs.P99).OrThrow();
        var rate = RequestsPerSecond.Parse(requestsPerSecond).OrThrow();
        return new ApiLoadTestResult(requests, duration, failed, average, p95, p99, rate, [], outcome);
    }

    // A slow first batch, then 11 at full speed (500 events/s): 2.5 s lost, no noise to give a margin.
    private static readonly IReadOnlyList<WarmupBatch> WarmupEventBatches = BuildEventBatches();

    private static IReadOnlyList<WarmupBatch> BuildEventBatches()
    {
        var slow = new WarmupBatch(500, TimeSpan.FromSeconds(3.5));
        var fullSpeed = new WarmupBatch(500, TimeSpan.FromSeconds(1));
        var steady = Enumerable.Repeat(fullSpeed, 11);
        return [slow, .. steady];
    }

    // Too few batches to tell what full speed is.
    private static readonly IReadOnlyList<WarmupBatch> WarmupApiBatches = [new(1000, TimeSpan.FromSeconds(2)), new(1000, TimeSpan.FromSeconds(1))];

    private static RunResult BuildRun(ApiLoadTestOutcome outcome, int totalRequests, int failedRequests)
    {
        var processId = ProcessId.Parse(4242).OrThrow();
        var warmupStart = Start.AddSeconds(1);
        var warmupEnd = Start.AddSeconds(4);
        var warmupEvents = new WarmupAmount(6000, true, TimeSpan.FromSeconds(13.5), WarmupEventBatches);
        var warmupApiCalls = new WarmupAmount(60000, false, TimeSpan.FromSeconds(45.25), WarmupApiBatches);
        var warmupWriteApiCalls = new WarmupAmount(12000, true, TimeSpan.FromSeconds(20), []);
        var warmup = new WarmupOutput(warmupStart, warmupEnd, warmupEvents, warmupApiCalls, warmupWriteApiCalls);
        var published = EventCount.Parse(1000).OrThrow();
        var publishDuration = TimeSpan.FromSeconds(2);
        var rate = EventsPerSecond.Parse(500).OrThrow();
        var publishMetrics = new PublishMetrics(published, publishDuration, rate);
        var eventTestStart = Start.AddSeconds(5);
        var eventTestEnd = Start.AddSeconds(10);
        var storedEvents = RowCount.Parse(998).OrThrow();
        var eventsCpu = TimeSpan.FromSeconds(2.5);
        var eventTest = new EventTestOutput(publishMetrics, eventTestStart, eventTestEnd, eventsCpu, storedEvents, []);
        var apiDuration = TimeSpan.FromSeconds(90);
        var apiResult = BuildApiResult(totalRequests, apiDuration, failedRequests, (3, 5, 9), 100, outcome);
        var apiTestStart = Start.AddSeconds(11);
        var apiTestEnd = Start.AddSeconds(101);
        var apiCpu = TimeSpan.FromSeconds(9);
        var apiTest = new ApiTestOutput(apiResult, apiTestStart, apiTestEnd, apiCpu);
        var completed = new ApiLoadTestOutcome.Completed();
        var writeApiResult = BuildApiResult(4500, apiDuration, 2, (6, 10, 18), 50, completed);
        var writeApiTestStart = Start.AddSeconds(102);
        var writeApiTestEnd = Start.AddSeconds(192);
        var writeApiCpu = TimeSpan.FromSeconds(4.5);
        var writeApi = new ApiTestOutput(writeApiResult, writeApiTestStart, writeApiTestEnd, writeApiCpu);
        var storedWrites = RowCount.Parse(4499).OrThrow();
        var writeApiTest = new WriteApiTestOutput(writeApi, storedWrites);
        var stops = new MonitorStops();
        var monitorsStopped = Start.AddSeconds(192.5);
        var samples = new MonitorSamples([], [], [], stops, monitorsStopped);
        return new RunResult(Guid.Empty, Start, processId, warmup, eventTest, apiTest, writeApiTest, samples);
    }

    private static TestReport BuildReport(RunResult run, IReadOnlyCollection<ProcessMetrics> processMetrics, IReadOnlyCollection<DockerMetrics> rabbitMqMetrics)
    {
        var config = BuildConfig();
        return TestReportContent.Build(run, config, processMetrics, [], rabbitMqMetrics, [], Machine);
    }

    public sealed class CalculatePercentage
    {
        [Theory]
        [InlineData(1, 4, 25.0)]
        [InlineData(0, 0, 0.0)]
        public void NoTotal_IsZero(int part, int total, double expected)
        {
            var percentage = TestReportContent.CalculatePercentage(part, total);
            Assert.Equal(expected, percentage);
        }
    }

    public sealed class Build
    {
        [Fact]
        public void AMachine_IsDescribedAsGiven()
        {
            var completed = new ApiLoadTestOutcome.Completed();
            var run = BuildRun(completed, totalRequests: 9000, failedRequests: 0);
            var cpu = new CpuInfo { Model = "Test CPU", LogicalProcessors = 8, PhysicalProcessors = 4, SpeedMhz = 3686.4 };
            var ram = new RamInfo { TotalGb = 16, Speed = "5200 MHz", Type = "DDR5", Manufacturer = "Samsung" };
            var disk = new DiskInfo { Name = "Samsung SSD 990 PRO 2TB", Size = "1.9T", Type = "SSD (NVMe)", Model = "Samsung SSD 990 PRO 2TB" };
            var expected = new SystemInfo
            {
                Os = "Linux",
                OsRelease = "Ubuntu 24.04.5 LTS",
                OsVersion = "Unix 6.6.87.2",
                WslVersion = "WSL2",
                Cpu = cpu,
                Ram = ram,
                RamSource = Reporting.HardwareSource.WindowsHost,
                Disks = [disk],
                DisksSource = Reporting.HardwareSource.WindowsHost,
            };

            var report = BuildReport(run, [], []);
            Assert.Equivalent(expected, report.System, strict: true);
        }

        [Fact]
        public void RamThatCouldNotBeRead_IsLeftOutAndSaysWhereItWasAsked()
        {
            var completed = new ApiLoadTestOutcome.Completed();
            var run = BuildRun(completed, totalRequests: 9000, failedRequests: 0);
            var unknownRam = new Option<MachineRam>.None();
            var machine = Machine with { Ram = unknownRam, RamSource = SystemMonitoring.HardwareSource.Wsl };
            var config = BuildConfig();

            var report = TestReportContent.Build(run, config, [], [], [], [], machine);
            Assert.Null(report.System.Ram);
            Assert.Equal(Reporting.HardwareSource.Wsl, report.System.RamSource);
        }

        [Fact]
        public void TotalRuntime_EndsWhenTheMonitorsStopped()
        {
            var completed = new ApiLoadTestOutcome.Completed();
            var run = BuildRun(completed, totalRequests: 9000, failedRequests: 0);

            var report = BuildReport(run, [], []);
            Assert.Equal(192.5, report.TotalRuntimeSeconds);
        }

        [Fact]
        public void PhaseTimes_ArePlacedInSecondsSinceTheStart()
        {
            var completed = new ApiLoadTestOutcome.Completed();
            var run = BuildRun(completed, totalRequests: 9000, failedRequests: 0);
            var expected = new PhaseTimestamps
            {
                Phase1Start = 5,
                Phase1End = 7,
                Phase2Start = 5,
                Phase2End = 10,
                Phase3Start = 11,
                Phase3End = 101,
                Phase4Start = 102,
                Phase4End = 192,
            };

            var report = BuildReport(run, [], []);
            Assert.Equal(expected, report.PhaseTimestamps);
            Assert.Equal(200, report.Results.Phase2Consume.ThroughputEventsPerSec);
            Assert.Equal("90s", report.Configuration.ApiDuration);
            Assert.Equal("http://localhost:8094/kpi", report.Configuration.ApiEndpoint);
            Assert.Equal("http://localhost:8094/instrument-status", report.Configuration.WriteApiEndpoint);
            Assert.Equal(50, report.Configuration.WarmupEvents);
            Assert.Equal(10, report.Configuration.WarmupApiCalls);
        }

        [Fact]
        public void AWarmup_RecordsHowMuchItDidHowLongItTookWhetherItWasSteadyAndTheTimeItLost()
        {
            var completed = new ApiLoadTestOutcome.Completed();
            var run = BuildRun(completed, totalRequests: 9000, failedRequests: 0);
            var expected = new WarmupResults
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
                EventsLostSeconds = 2.5,
                EventsLostMarginSeconds = 0,
                ApiLostSeconds = null,
                ApiLostMarginSeconds = null,
                WriteApiLostSeconds = null,
                WriteApiLostMarginSeconds = null,
            };
            IReadOnlyList<WarmupBatchResult> expectedApiBatches = [new() { Units = 1000, Seconds = 2 }, new() { Units = 1000, Seconds = 1 }];

            var report = BuildReport(run, [], []);
            var warmup = report.Results.Phase0Warmup!;
            Assert.Equal(expected, warmup with { EventsBatches = null, ApiBatches = null, WriteApiBatches = null });
            Assert.Equal(12, warmup.EventsBatches!.Count);
            Assert.Equal(expectedApiBatches, warmup.ApiBatches);
            Assert.Empty(warmup.WriteApiBatches!);
        }

        [Fact]
        public void AWriteApiTest_IsReportedApartFromTheReadApiTest()
        {
            var completed = new ApiLoadTestOutcome.Completed();
            var run = BuildRun(completed, totalRequests: 9000, failedRequests: 0);

            var report = BuildReport(run, [], []);
            var writeApi = Assert.IsType<ApiResults>(report.Results.Phase4WriteApi);
            Assert.Equal(4500, writeApi.TotalRequests);
            Assert.Equal(2, writeApi.ErrorCount);
            Assert.Equal(50, writeApi.ThroughputCallsPerSec);
            Assert.Equal(9000, report.Results.Phase3Api.TotalRequests);
        }

        [Fact]
        public void K6LinesThatCouldNotBeRead_AreCountedForTheTestTheyBelongTo()
        {
            var completed = new ApiLoadTestOutcome.Completed();
            var run = BuildRun(completed, totalRequests: 9000, failedRequests: 0);
            var unreadable = LineCount.Parse(3).OrThrow();
            var result = run.ApiTest.Result with { UnreadableLines = unreadable };
            var apiTest = run.ApiTest with { Result = result };
            var withUnreadable = run with { ApiTest = apiTest };

            var report = BuildReport(withUnreadable, [], []);
            Assert.Equal(3, report.Results.Phase3Api.UnreadableK6Lines);
            Assert.Equal(0, report.Results.Phase4WriteApi?.UnreadableK6Lines);
        }

        [Fact]
        public void StoredRows_AreRecordedWithTheTestersVersion()
        {
            var completed = new ApiLoadTestOutcome.Completed();
            var run = BuildRun(completed, totalRequests: 9000, failedRequests: 0);

            var report = BuildReport(run, [], []);
            Assert.Equal(998, report.Results.Phase2Consume.EventsStored);
            Assert.Equal(4499, report.Results.Phase4WriteApi?.RowsStored);
            Assert.Null(report.Results.Phase3Api.RowsStored);
            Assert.Matches(@"^\d+\.\d+\.\d+", report.TesterVersion);
        }

        [Fact]
        public void CpuReadings_StoreTheServicesCpuTimeAndTheCpuPerUnitOfWork()
        {
            // 2.5 s of CPU in the 5 s event test (1,000 events) and 9 s in the 90 s read API test (9,000 successful calls).
            var completed = new ApiLoadTestOutcome.Completed();
            var run = BuildRun(completed, totalRequests: 9000, failedRequests: 0);

            var report = BuildReport(run, [], []);
            var cpu = Assert.IsType<RunSummary>(report.Summary).Cpu;
            Assert.Equal(2.5, report.Results.Phase2Consume.CpuSeconds);
            Assert.Equal(9, report.Results.Phase3Api.CpuSeconds);
            Assert.Equal(4.5, report.Results.Phase4WriteApi?.CpuSeconds);
            Assert.Equal(50, cpu.EventsPercent);
            Assert.Equal(10, cpu.ApiPercent);
            Assert.Equal(2.5, cpu.MsPerEvent);
            Assert.Equal(1, cpu.MsPerCall);
        }

        [Fact]
        public void TheApiTestWasAborted_RecordsTheReasonAndTheShares()
        {
            var aborted = new ApiLoadTestOutcome.Aborted("Aborting: 3 consecutive failures detected");
            var run = BuildRun(aborted, totalRequests: 4, failedRequests: 3);

            var report = BuildReport(run, [], []);
            var api = report.Results.Phase3Api;
            Assert.True(api.WasAborted);
            Assert.Equal("Aborting: 3 consecutive failures detected", api.AbortReason);
            Assert.Equal(1, api.SuccessCount);
            Assert.Equal(25, api.SuccessPercentage);
            Assert.Equal(75, api.ErrorPercentage);
        }

        [Fact]
        public void NoApiRequestWasMade_GivesZeroSharesNotNaN()
        {
            var completed = new ApiLoadTestOutcome.Completed();
            var run = BuildRun(completed, totalRequests: 0, failedRequests: 0);

            var report = BuildReport(run, [], []);
            Assert.Equal(0, report.Results.Phase3Api.SuccessPercentage);
            Assert.Equal(0, report.Results.Phase3Api.ErrorPercentage);
            Assert.Null(report.Results.Phase3Api.AbortReason);
        }

        [Fact]
        public void NoSamples_NamesTheServiceAndContainersUnknown()
        {
            var completed = new ApiLoadTestOutcome.Completed();
            var run = BuildRun(completed, totalRequests: 1, failedRequests: 0);
            var expected = new ContainerInfo { Name = "performancetest-rabbitmq", Id = "unknown" };

            var report = BuildReport(run, [], []);
            Assert.Equal("unknown", report.MonitoredProcess.Name);
            Assert.Equal(4242, report.MonitoredProcess.Pid);
            Assert.Equal(ProcessMonitor.CpuTimeResolution.TotalMilliseconds, report.MonitoredProcess.CpuTimeResolutionMs);
            Assert.Equal(expected, report.RabbitMqContainerInfo);
        }
    }
}
