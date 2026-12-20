using System.Text.Json;
using PerformanceTester.Functional;
using PerformanceTester.Reporting.Files;

namespace PerformanceTester.Reporting.Tests.Files;

public sealed class ReportFilesTests
{
    private static JsonElement Parse(ReportFile file) => JsonDocument.Parse(file.Json).RootElement;

    private static Dictionary<string, string> Supplementary(IReadOnlyList<ReportFile> files) =>
        ReportFiles.SupplementarySuffixes.ToDictionary(
            suffix => suffix,
            suffix => files.Single(file => file.Name.EndsWith($".{suffix}.json", StringComparison.Ordinal)).Json);

    [Fact]
    public void Write_ShouldNameTheEightFilesAfterTheDateAndTheService()
    {
        var report = Reports.WithSamples();
        string[] expected =
        [
            "test-report-20261217_090507-go-referenceservice.json",
            "test-report-20261217_090507-go-referenceservice.events-throughput.json",
            "test-report-20261217_090507-go-referenceservice.api-throughput.json",
            "test-report-20261217_090507-go-referenceservice.resource-metrics.json",
            "test-report-20261217_090507-go-referenceservice.system-metrics.json",
            "test-report-20261217_090507-go-referenceservice.rabbitmq-metrics.json",
            "test-report-20261217_090507-go-referenceservice.postgres-metrics.json",
            "test-report-20261217_090507-go-referenceservice.write-api-throughput.json",
        ];

        var files = ReportFiles.Write(report);
        var names = files.Select(file => file.Name);
        Assert.Equal(expected, names);
    }

    [Fact]
    public void Write_ShouldRoundTheMainFileAsThePythonTesterDid()
    {
        var report = Reports.WithSamples();

        var files = ReportFiles.Write(report);
        var main = Parse(files[0]);
        Assert.Equal("2026-12-17 09:05:07", main.GetProperty("test_date").GetString());
        Assert.Equal(41.235, main.GetProperty("total_runtime_seconds").GetDouble());
        Assert.Equal(5.123, main.GetProperty("phase_timestamps").GetProperty("phase1_start").GetDouble());
        Assert.Equal(42.68, main.GetProperty("results").GetProperty("phase1_publish").GetProperty("throughput_events_per_sec").GetDouble());
        Assert.Equal(100, main.GetProperty("results").GetProperty("phase3_api").GetProperty("throughput_calls_per_sec").GetDouble());
        Assert.Equal(100, main.GetProperty("results").GetProperty("phase3_api").GetProperty("success_percentage").GetDouble());
        Assert.Equal(0.816, main.GetProperty("results").GetProperty("phase3_api").GetProperty("avg_response_time_ms").GetDouble());
        Assert.Equal(1.34, main.GetProperty("results").GetProperty("phase3_api").GetProperty("p95_response_time_ms").GetDouble());
    }

    [Fact]
    public void Write_ShouldWriteDatesTheSameWayWhateverTheCulture()
    {
        var report = Reports.WithSamples();

        // Finnish uses '.' as the time separator, so a culture-sensitive format would write 09.05.07.
        var files = Cultures.Under(Cultures.Finnish, () => ReportFiles.Write(report));
        var main = Parse(files[0]);
        var events = Parse(files[1]);
        Assert.Equal("2026-12-17 09:05:07", main.GetProperty("test_date").GetString());
        Assert.Equal("2026-12-17T09:05:13.000000", events.GetProperty("samples")[0].GetProperty("timestamp").GetString());
    }

    [Fact]
    public void Write_ShouldSummariseTheResourcesOverTheMeasuredWindowOnly()
    {
        // Idle samples before the event test (2 s) and after the API test (45 s) are written but not averaged.
        var report = Reports.WithSamples();
        var before = report.ProcessResourceSamples[0] with { ElapsedSeconds = 2, CpuPercent = 0 };
        var after = report.ProcessResourceSamples[1] with { ElapsedSeconds = 45, CpuPercent = 0 };
        IReadOnlyList<ProcessResourceSample> withIdle = [before, .. report.ProcessResourceSamples, after];
        var idleReport = report with { ProcessResourceSamples = withIdle };

        var files = ReportFiles.Write(idleReport);
        var resources = Parse(files[3]);
        var summary = resources.GetProperty("summary");
        Assert.Equal(16.17, summary.GetProperty("avg_cpu_percent").GetDouble());
        Assert.Equal(4, resources.GetProperty("samples").GetArrayLength());
    }

    [Fact]
    public void Write_ShouldSummariseTheEventsWithoutZerosInTheMinimum()
    {
        var report = Reports.WithSamples();

        var files = ReportFiles.Write(report);
        var summary = Parse(files[1]).GetProperty("summary");
        Assert.Equal(50, summary.GetProperty("avg_events_per_second").GetDouble());
        Assert.Equal(50.13, summary.GetProperty("min_events_per_second").GetDouble());
        Assert.Equal(50, summary.GetProperty("total_events").GetInt32());
        Assert.Equal(2, summary.GetProperty("total_samples").GetInt32());
    }

    [Fact]
    public void Write_WhenTheContainersAreUnknown_ShouldNameThemByDefault()
    {
        var report = Reports.WithSamples();

        var files = ReportFiles.Write(report);
        var rabbitMq = Parse(files[5]).GetProperty("container_info");
        var postgres = Parse(files[6]).GetProperty("container_info");
        Assert.Equal("performancetest-rabbitmq", rabbitMq.GetProperty("name").GetString());
        Assert.Equal("unknown", rabbitMq.GetProperty("id").GetString());
        Assert.Equal("performancetest-postgres", postgres.GetProperty("name").GetString());
    }

    [Theory]
    [InlineData("test-report-20261217_090507-go.json", true)]
    [InlineData("test-report-20261217_090507-go.events-throughput.json", false)]
    [InlineData("test-report-20261217_090507-go.system-metrics.json", false)]
    [InlineData("test-report-20261217_090507-api-throughput-service.json", true)]
    [InlineData("comparison-report.md", false)]
    public void IsMainReport_ShouldTellTheMainFileFromTheSupplementaryOnes(string fileName, bool expected)
    {
        var isMain = ReportFiles.IsMainReport(fileName);
        Assert.Equal(expected, isMain);
    }

    [Fact]
    public void Read_ShouldReadBackWhatWriteWrote()
    {
        // Already rounded as the files keep it, so every field must come back as it was.
        var report = Reports.Rounded();
        var files = ReportFiles.Write(report);
        var supplementary = Supplementary(files);

        var read = ReportFiles.Read(files[0].Name, files[0].Json, supplementary);
        var loaded = Assert.IsType<Result<TestReport, string>.Success>(read).Value;
        Assert.Equivalent(report, loaded, strict: true);
    }

    [Fact]
    public void Read_ShouldReadBackTheValuesRoundedAsTheFilesKeepThem()
    {
        var report = Reports.WithSamples();
        var files = ReportFiles.Write(report);
        var supplementary = Supplementary(files);
        // Rounded half to even, as Python rounds: a memory percent of 50.625 becomes 50.62. The report has no warmup,
        // write API test or container samples, and its containers are named by default.
        var rounded = Reports.Rounded();
        var phases = rounded.PhaseTimestamps with { Phase4Start = null, Phase4End = null };
        var results = rounded.Results with { Phase0Warmup = null, Phase4WriteApi = null };
        var expected = rounded with
        {
            PhaseTimestamps = phases,
            Results = results,
            WriteApiThroughputSamples = [],
            RabbitMqResourceSamples = [],
            RabbitMqContainerInfo = new ContainerInfo { Name = "performancetest-rabbitmq", Id = "unknown" },
            PostgresResourceSamples = [],
            PostgresContainerInfo = new ContainerInfo { Name = "performancetest-postgres", Id = "unknown" },
        };

        var read = ReportFiles.Read(files[0].Name, files[0].Json, supplementary);
        var loaded = Assert.IsType<Result<TestReport, string>.Success>(read).Value;
        Assert.Equivalent(expected, loaded, strict: true);
    }

    [Fact]
    public void Read_WhenAFileWasEditedWithLineBreaks_ShouldCleanTheText()
    {
        var edited = Reports.WithSamples();
        var process = edited.MonitoredProcess with { Name = "go\nservice" };
        var cpu = edited.System.Cpu with { Model = "Test\r\nCPU" };
        var system = edited.System with { Cpu = cpu };
        var configuration = edited.Configuration with { ApiDuration = "30s\n" };
        var report = edited with { MonitoredProcess = process, System = system, Configuration = configuration };
        var files = ReportFiles.Write(report);
        var supplementary = Supplementary(files);

        var read = ReportFiles.Read(files[0].Name, files[0].Json, supplementary);
        var loaded = Assert.IsType<Result<TestReport, string>.Success>(read).Value;
        Assert.Equal("go service", loaded.MonitoredProcess.Name);
        Assert.Equal("Test CPU", loaded.System.Cpu.Model);
        Assert.Equal("30s", loaded.Configuration.ApiDuration);
    }

    [Fact]
    public void Read_WhenASupplementaryFileIsMissing_ShouldSaySo()
    {
        var report = Reports.WithSamples();
        var files = ReportFiles.Write(report);
        var supplementary = Supplementary(files);
        supplementary.Remove("system-metrics");

        var read = ReportFiles.Read(files[0].Name, files[0].Json, supplementary);
        var failure = Assert.IsType<Result<TestReport, string>.Failure>(read);
        Assert.Equal("test-report-20261217_090507-go-referenceservice.system-metrics.json is missing", failure.Error);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("""{"test_date":"yesterday"}""")]
    public void Read_WhenTheMainFileIsInvalid_ShouldSaySo(string mainJson)
    {
        var report = Reports.WithSamples();
        var files = ReportFiles.Write(report);
        var supplementary = Supplementary(files);

        var read = ReportFiles.Read("test-report-x.json", mainJson, supplementary);
        var failure = Assert.IsType<Result<TestReport, string>.Failure>(read);
        Assert.StartsWith("test-report-x.json isn't a valid report file", failure.Error);
    }

    [Fact]
    public void Read_ShouldReadBackTheWarmup()
    {
        var withSamples = Reports.WithSamples();
        var warmup = new WarmupResults
        {
            Mode = "until-steady",
            Events = 3500,
            EventsSteady = true,
            EventsSeconds = 12.34567,
            ApiCalls = 6000,
            ApiSteady = false,
            ApiSeconds = 8.5,
            WriteApiCalls = 2000,
            WriteApiSteady = true,
            WriteApiSeconds = 4.00049,
        };
        var results = withSamples.Results with { Phase0Warmup = warmup };
        var report = withSamples with { Results = results };
        var files = ReportFiles.Write(report);
        var supplementary = Supplementary(files);
        var expected = warmup with { EventsSeconds = 12.346, WriteApiSeconds = 4 };

        var read = ReportFiles.Read(files[0].Name, files[0].Json, supplementary);
        var loaded = Assert.IsType<Result<TestReport, string>.Success>(read).Value;
        Assert.Equal(expected, loaded.Results.Phase0Warmup);
    }

    [Fact]
    public void Read_WhenTheReportHasNoWarmup_ShouldHaveNone()
    {
        var report = Reports.WithSamples();
        var files = ReportFiles.Write(report);
        var supplementary = Supplementary(files);

        var read = ReportFiles.Read(files[0].Name, files[0].Json, supplementary);
        var loaded = Assert.IsType<Result<TestReport, string>.Success>(read).Value;
        Assert.Null(loaded.Results.Phase0Warmup);
    }

    [Fact]
    public void Read_WhenTheApiTestWasAborted_ShouldReadBackTheAbortAndItsReason()
    {
        var rounded = Reports.Rounded();
        var api = rounded.Results.Phase3Api with { WasAborted = true, AbortReason = "Aborting: 5 consecutive failures detected" };
        var results = rounded.Results with { Phase3Api = api };
        var report = rounded with { Results = results };
        var files = ReportFiles.Write(report);
        var supplementary = Supplementary(files);

        var read = ReportFiles.Read(files[0].Name, files[0].Json, supplementary);
        var loaded = Assert.IsType<Result<TestReport, string>.Success>(read).Value;
        Assert.Equal(results, loaded.Results);
    }

    [Fact]
    public void Read_WhenTheWriteApiTestWasAborted_ShouldReadBackTheAbortAndItsReason()
    {
        var rounded = Reports.Rounded();
        var writeApi = rounded.Results.Phase3Api with { WasAborted = true, AbortReason = "the service is down", TotalRequests = 600 };
        var results = rounded.Results with { Phase4WriteApi = writeApi };
        var report = rounded with { Results = results };
        var files = ReportFiles.Write(report);
        var supplementary = Supplementary(files);

        var read = ReportFiles.Read(files[0].Name, files[0].Json, supplementary);
        var loaded = Assert.IsType<Result<TestReport, string>.Success>(read).Value;
        Assert.Equal(results, loaded.Results);
    }

    [Fact]
    public void Write_WhenTheApiTestWasAborted_ShouldWriteTheAbortInTheMainFile()
    {
        var withSamples = Reports.WithSamples();
        var api = withSamples.Results.Phase3Api with { WasAborted = true, AbortReason = "Aborting: 5 consecutive failures detected" };
        var results = withSamples.Results with { Phase3Api = api };
        var report = withSamples with { Results = results };

        var files = ReportFiles.Write(report);
        var phase3 = Parse(files[0]).GetProperty("results").GetProperty("phase3_api");
        Assert.True(phase3.GetProperty("was_aborted").GetBoolean());
        Assert.Equal("Aborting: 5 consecutive failures detected", phase3.GetProperty("abort_reason").GetString());
    }

    [Fact]
    public void Read_WhenTheReportIsFromBeforeTheWriteTest_ShouldHaveNoWriteApiTest()
    {
        var report = Reports.WithSamples();
        var files = ReportFiles.Write(report);
        var supplementary = Supplementary(files);
        supplementary.Remove("write-api-throughput");

        var read = ReportFiles.Read(files[0].Name, files[0].Json, supplementary);
        var loaded = Assert.IsType<Result<TestReport, string>.Success>(read).Value;
        Assert.Null(loaded.Results.Phase4WriteApi);
        Assert.Null(loaded.PhaseTimestamps.Phase4Start);
        Assert.Empty(loaded.WriteApiThroughputSamples);
    }

    [Fact]
    public void Read_WhenTheContainerFilesAreMissing_ShouldHaveNoContainerSamples()
    {
        var report = Reports.WithSamples();
        var files = ReportFiles.Write(report);
        var supplementary = Supplementary(files);
        supplementary.Remove("rabbitmq-metrics");
        supplementary.Remove("postgres-metrics");

        var read = ReportFiles.Read(files[0].Name, files[0].Json, supplementary);
        var loaded = Assert.IsType<Result<TestReport, string>.Success>(read).Value;
        Assert.Empty(loaded.RabbitMqResourceSamples);
        Assert.Null(loaded.PostgresContainerInfo);
    }
}
