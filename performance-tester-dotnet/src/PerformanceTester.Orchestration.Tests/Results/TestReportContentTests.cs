using PerformanceTester.ApiLoadTesting;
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
using PerformanceTester.SystemMonitoring;

namespace PerformanceTester.Orchestration.Tests.Results;

public sealed class TestReportContentTests
{
    private static readonly DateTime Start = new(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc);

    private static readonly CpuInfo Cpu = new() { Model = "Test CPU", LogicalProcessors = 8, PhysicalProcessors = 4 };
    private static readonly RamInfo Ram = new() { TotalGb = 16 };
    private static readonly SystemInfo Machine = new()
    {
        Os = "Linux",
        OsRelease = "6.18",
        OsVersion = "#1",
        Cpu = Cpu,
        Ram = Ram,
        Disks = [],
    };

    private static TestConfiguration Config()
    {
        var eventCount = EventCount.Create(1000).OrThrow();
        var apiDuration = ApiDuration.Parse("90s").OrThrow();
        var workers = WorkerCount.Parse(2).OrThrow();
        var port = Port.Create(8094).OrThrow();
        var warmupEvents = WarmupEventsCount.Parse(50).OrThrow();
        var warmupCalls = WarmupApiCallsCount.Parse(10).OrThrow();
        var database = DatabaseName.Create("go_db").OrThrow();
        var folder = ResultsOutputFolder.Create("results").OrThrow();
        var rabbitMq = RabbitMqContainerName.Parse("performancetest-rabbitmq").OrThrow();
        var postgres = PostgresContainerName.Parse("performancetest-postgres").OrThrow();
        var timeout = InactivityTimeout.Parse("120s").OrThrow();
        var warmupTimeout = InactivityTimeout.Parse("30s").OrThrow();
        var limit = MaxConsecutiveFailures.Parse(3).OrThrow();
        return new TestConfiguration(eventCount, apiDuration, workers, port, warmupEvents, warmupCalls, database, folder, rabbitMq, postgres, timeout, warmupTimeout, limit);
    }

    private static RunResult Run(ApiLoadTestOutcome outcome, int totalRequests, int failedRequests)
    {
        var processId = ProcessId.Create(4242).OrThrow();
        var warmupStart = Start.AddSeconds(1);
        var warmupEnd = Start.AddSeconds(4);
        var warmup = new PhaseWindow(warmupStart, warmupEnd);
        var published = EventCount.Create(1000).OrThrow();
        var publishDuration = TimeSpan.FromSeconds(2);
        var rate = EventsPerSecond.Create(500).OrThrow();
        var publishMetrics = new PublishMetrics(published, publishDuration, rate);
        var eventTestStart = Start.AddSeconds(5);
        var eventTestEnd = Start.AddSeconds(10);
        var eventTest = new EventTestOutput(publishMetrics, eventTestStart, eventTestEnd);
        var apiDuration = TimeSpan.FromSeconds(90);
        var apiResult = new ApiLoadTestResult(totalRequests, apiDuration, failedRequests, 3, 5, 9, 100, [], outcome);
        var apiTestStart = Start.AddSeconds(11);
        var apiTestEnd = Start.AddSeconds(101);
        var apiTest = new ApiTestOutput(apiResult, apiTestStart, apiTestEnd);
        return new RunResult(Guid.Empty, Start, processId, warmup, eventTest, apiTest);
    }

    private static TestReport Build(RunResult run, IReadOnlyCollection<ProcessMetrics> processMetrics, IReadOnlyCollection<DockerMetrics> rabbitMqMetrics)
    {
        var config = Config();
        return TestReportContent.Build(run, config, [], processMetrics, [], rabbitMqMetrics, [], Machine);
    }

    [Theory]
    [InlineData(30, "30s")]
    [InlineData(90, "90s")]
    [InlineData(120, "2m")]
    [InlineData(5400, "90m")]
    [InlineData(3600, "1h")]
    [InlineData(0, "0s")]
    public void DurationText_ShouldUseTheLargestUnitThatDividesIt(int seconds, string expected)
    {
        var duration = TimeSpan.FromSeconds(seconds);
        var text = TestReportContent.DurationText(duration);
        Assert.Equal(expected, text);
    }

    [Theory]
    [InlineData(1, 4, 25.0)]
    [InlineData(0, 0, 0.0)]
    public void Percentage_ShouldBeZeroWithoutATotal(int part, int total, double expected)
    {
        var percentage = TestReportContent.Percentage(part, total);
        Assert.Equal(expected, percentage);
    }

    [Fact]
    public void Build_ShouldPlaceThePhasesInSecondsSinceTheStart()
    {
        var completed = new ApiLoadTestOutcome.Completed();
        var run = Run(completed, totalRequests: 9000, failedRequests: 0);
        var expected = new PhaseTimestamps { Phase1Start = 5, Phase1End = 7, Phase2Start = 5, Phase2End = 10, Phase3Start = 11, Phase3End = 101 };

        var report = Build(run, [], []);
        Assert.Equal(expected, report.PhaseTimestamps);
        Assert.Equal(101, report.TotalRuntimeSeconds);
        Assert.Equal(200, report.Results.Phase2Consume.ThroughputEventsPerSec);
        Assert.Equal("90s", report.Configuration.ApiDuration);
        Assert.Equal("http://localhost:8094/kpi", report.Configuration.ApiEndpoint);
    }

    [Fact]
    public void Build_WhenTheApiTestWasAborted_ShouldRecordTheReasonAndTheShares()
    {
        var aborted = new ApiLoadTestOutcome.Aborted("Aborting: 3 consecutive failures detected");
        var run = Run(aborted, totalRequests: 4, failedRequests: 3);

        var report = Build(run, [], []);
        var api = report.Results.Phase3Api;
        Assert.True(api.WasAborted);
        Assert.Equal("Aborting: 3 consecutive failures detected", api.AbortReason);
        Assert.Equal(1, api.SuccessCount);
        Assert.Equal(25, api.SuccessPercentage);
        Assert.Equal(75, api.ErrorPercentage);
    }

    [Fact]
    public void Build_WhenNoApiRequestWasMade_ShouldGiveZeroSharesNotNaN()
    {
        var completed = new ApiLoadTestOutcome.Completed();
        var run = Run(completed, totalRequests: 0, failedRequests: 0);

        var report = Build(run, [], []);
        Assert.Equal(0, report.Results.Phase3Api.SuccessPercentage);
        Assert.Equal(0, report.Results.Phase3Api.ErrorPercentage);
        Assert.Null(report.Results.Phase3Api.AbortReason);
    }

    [Fact]
    public void Build_WhenNoSamples_ShouldNameTheServiceAndContainersUnknown()
    {
        var completed = new ApiLoadTestOutcome.Completed();
        var run = Run(completed, totalRequests: 1, failedRequests: 0);
        var expected = new ContainerInfo { Name = "performancetest-rabbitmq", Id = "unknown" };

        var report = Build(run, [], []);
        Assert.Equal("unknown", report.MonitoredProcess.Name);
        Assert.Equal(4242, report.MonitoredProcess.Pid);
        Assert.Equal(expected, report.RabbitMqContainerInfo);
    }
}
