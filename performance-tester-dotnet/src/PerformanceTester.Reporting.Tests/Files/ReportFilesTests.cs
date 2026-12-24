using System.Text.Json;
using PerformanceTester.Functional;
using PerformanceTester.Reporting.Files;

namespace PerformanceTester.Reporting.Tests.Files;

public sealed class ReportFilesTests
{
    private static JsonElement Parse(ReportFile file) => JsonDocument.Parse(file.Json).RootElement;

    private static readonly Dictionary<string, string> NoLegacyFiles = [];

    private static Result<TestReport, string> ReadBack(ReportFile file) => ReportFiles.Read(file.Name, file.Json, NoLegacyFiles);

    public sealed class Write
    {
        [Fact]
        public void AnyReport_NamesTheFileAfterTheDateAndTheService()
        {
            var report = Reports.WithSamples();

            var file = ReportFiles.Write(report);
            Assert.Equal("test-report-20261217_090507-go-referenceservice.json", file.Name);
        }

        [Fact]
        public void AnyReport_WritesItWholeWithTheSummaryTheTestComputed()
        {
            // The samples are in the file, and the summary computed from them when the test ended: the comparison and the
            // chart read it.
            string[] expected =
            [
                "test_date", "total_runtime_seconds", "phase_timestamps", "monitored_process", "system", "configuration",
                "results", "summary", "events_throughput_samples", "api_throughput_samples", "write_api_throughput_samples",
                "process_resource_samples", "system_resource_samples", "rabbit_mq_resource_samples",
                "rabbit_mq_container_info", "postgres_resource_samples", "postgres_container_info",
            ];
            var report = Reports.BuildRounded();

            var file = ReportFiles.Write(report);
            var names = Parse(file).EnumerateObject().Select(property => property.Name).Order();
            var expectedNames = expected.Order();
            Assert.Equal(expectedNames, names);
        }

        [Fact]
        public void CpuTimes_AreRoundedAndTheSummaryKeptAsComputed()
        {
            var report = Reports.WithSamples();
            var consume = report.Results.Phase2Consume with { CpuSeconds = 0.78868 };
            var api = report.Results.Phase3Api with { CpuSeconds = 1.23456 };
            var results = report.Results with { Phase2Consume = consume, Phase3Api = api };
            var measured = report with { Results = results };

            var file = ReportFiles.Write(measured);
            var root = Parse(file);
            var cpu = root.GetProperty("summary").GetProperty("cpu");
            Assert.Equal(0.789, root.GetProperty("results").GetProperty("phase2_consume").GetProperty("cpu_seconds").GetDouble());
            Assert.Equal(1.235, root.GetProperty("results").GetProperty("phase3_api").GetProperty("cpu_seconds").GetDouble());
            Assert.Equal(7.89, cpu.GetProperty("ms_per_event").GetDouble());
            Assert.False(cpu.TryGetProperty("ms_per_call", out _));
        }

        [Fact]
        public void AnyReport_RoundsTheValues()
        {
            var report = Reports.WithSamples();

            var file = ReportFiles.Write(report);
            var root = Parse(file);
            var api = root.GetProperty("results").GetProperty("phase3_api");
            var eventSample = root.GetProperty("events_throughput_samples")[1];
            var processSample = root.GetProperty("process_resource_samples")[0];
            Assert.Equal(41.235, root.GetProperty("total_runtime_seconds").GetDouble());
            Assert.Equal(5.123, root.GetProperty("phase_timestamps").GetProperty("phase1_start").GetDouble());
            Assert.Equal(42.68, root.GetProperty("results").GetProperty("phase1_publish").GetProperty("throughput_events_per_sec").GetDouble());
            Assert.Equal(120, api.GetProperty("throughput_calls_per_sec").GetDouble());
            Assert.Equal(100, api.GetProperty("success_percentage").GetDouble());
            Assert.Equal(0.816, api.GetProperty("avg_response_time_ms").GetDouble());
            Assert.Equal(7, eventSample.GetProperty("elapsed_seconds").GetDouble());
            Assert.Equal(50.13, eventSample.GetProperty("rate").GetDouble());
            Assert.Equal(12.35, processSample.GetProperty("cpu_percent").GetDouble());
        }

        [Fact]
        public void AnyCulture_WritesDatesTheSameWay()
        {
            var report = Reports.WithSamples();

            // Finnish uses '.' as the time separator, so a culture-sensitive format would write 09.05.07.
            var file = Cultures.Under(Cultures.Finnish, () => ReportFiles.Write(report));
            var root = Parse(file);
            var sample = root.GetProperty("events_throughput_samples")[0];
            Assert.Equal("2026-12-17T09:05:07.000000", root.GetProperty("test_date").GetString());
            Assert.Equal("2026-12-17T09:05:13.000000", sample.GetProperty("timestamp").GetString());
        }

        [Fact]
        public void TheContainersAreUnknown_LeavesThemOut()
        {
            var report = Reports.WithSamples();

            var file = ReportFiles.Write(report);
            var root = Parse(file);
            Assert.False(root.TryGetProperty("rabbit_mq_container_info", out _));
            Assert.False(root.TryGetProperty("postgres_container_info", out _));
        }

        [Fact]
        public void TheApiTestWasAborted_WritesTheAbortInTheFile()
        {
            var withSamples = Reports.WithSamples();
            var api = withSamples.Results.Phase3Api with { WasAborted = true, AbortReason = "Aborting: 5 consecutive failures detected" };
            var results = withSamples.Results with { Phase3Api = api };
            var report = withSamples with { Results = results };

            var file = ReportFiles.Write(report);
            var phase3 = Parse(file).GetProperty("results").GetProperty("phase3_api");
            Assert.True(phase3.GetProperty("was_aborted").GetBoolean());
            Assert.Equal("Aborting: 5 consecutive failures detected", phase3.GetProperty("abort_reason").GetString());
        }
    }

    public sealed class IsReport
    {
        [Theory]
        [InlineData("test-report-20261217_090507-go.json", true)]
        [InlineData("test-report-20261217_090507-go.events-throughput.json", false)]
        [InlineData("test-report-20261217_090507-go.system-metrics.json", false)]
        [InlineData("test-report-20261217_090507-api-throughput-service.json", true)]
        [InlineData("comparison-report.md", false)]
        public void LegacySupplementaryFile_IsNotAReport(string fileName, bool expected)
        {
            var isReport = ReportFiles.IsReport(fileName);
            Assert.Equal(expected, isReport);
        }
    }

    public sealed class Read
    {
        [Fact]
        public void WrittenReport_ReadsBackWhatWasWritten()
        {
            // Already rounded as the files keep it, so every field must come back as it was.
            var report = Reports.BuildRounded();
            var file = ReportFiles.Write(report);

            var read = ReadBack(file);
            var loaded = Assert.IsType<Result<TestReport, string>.Success>(read).Value;
            Assert.Equivalent(report, loaded, strict: true);
        }

        [Fact]
        public void WrittenReport_ReadsBackTheValuesRoundedAsTheFileKeepsThem()
        {
            var report = Reports.WithSamples();
            var file = ReportFiles.Write(report);
            // Rounded half to even: a memory percent of 50.625 becomes 50.62. The report has no warmup,
            // write API test or containers.
            var rounded = Reports.BuildRounded();
            var phases = rounded.PhaseTimestamps with { Phase4Start = null, Phase4End = null };
            var results = rounded.Results with { Phase0Warmup = null, Phase4WriteApi = null };
            var expected = rounded with
            {
                PhaseTimestamps = phases,
                Results = results,
                WriteApiThroughputSamples = [],
                RabbitMqResourceSamples = [],
                RabbitMqContainerInfo = null,
                PostgresResourceSamples = [],
                PostgresContainerInfo = null,
                Summary = Reports.Summary,
            };

            var read = ReadBack(file);
            var loaded = Assert.IsType<Result<TestReport, string>.Success>(read).Value;
            Assert.Equivalent(expected, loaded, strict: true);
        }

        [Fact]
        public void AFileWasEditedWithLineBreaks_CleansTheText()
        {
            var edited = Reports.WithSamples();
            var process = edited.MonitoredProcess with { Name = "go\nservice" };
            var cpu = edited.System.Cpu with { Model = "Test\r\nCPU" };
            var system = edited.System with { Cpu = cpu };
            var configuration = edited.Configuration with { ApiDuration = "30s\n" };
            var report = edited with { MonitoredProcess = process, System = system, Configuration = configuration };
            var file = ReportFiles.Write(report);

            var read = ReadBack(file);
            var loaded = Assert.IsType<Result<TestReport, string>.Success>(read).Value;
            Assert.Equal("go service", loaded.MonitoredProcess.Name);
            Assert.Equal("Test CPU", loaded.System.Cpu.Model);
            Assert.Equal("30s", loaded.Configuration.ApiDuration);
        }

        [Theory]
        [InlineData("{ not json")]
        [InlineData("""{"test_date":"yesterday"}""")]
        [InlineData("[]")]
        public void TheFileIsInvalid_SaysSo(string json)
        {
            var read = ReportFiles.Read("test-report-x.json", json, NoLegacyFiles);
            var failure = Assert.IsType<Result<TestReport, string>.Failure>(read);
            Assert.StartsWith("test-report-x.json isn't a valid report file", failure.Error);
        }

        [Fact]
        public void ReportWithAWarmup_ReadsBackTheWarmup()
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
            var file = ReportFiles.Write(report);
            var expected = warmup with { EventsSeconds = 12.346, WriteApiSeconds = 4 };

            var read = ReadBack(file);
            var loaded = Assert.IsType<Result<TestReport, string>.Success>(read).Value;
            Assert.Equal(expected, loaded.Results.Phase0Warmup);
        }

        [Fact]
        public void ReportWithAWarmup_ReadsBackItsTimeLostAndItsBatchesRounded()
        {
            var withSamples = Reports.WithSamples();
            var warmup = new WarmupResults
            {
                Mode = "until-steady",
                Events = 1000,
                EventsSteady = false,
                EventsSeconds = 2.2,
                ApiCalls = 0,
                ApiSteady = false,
                ApiSeconds = 0,
                WriteApiCalls = 0,
                WriteApiSteady = false,
                WriteApiSeconds = 0,
                EventsLostSeconds = 0.41234,
                EventsLostMarginSeconds = 0.25049,
                EventsBatches = [new() { Units = 500, Seconds = 1.23456 }, new() { Units = 500, Seconds = 0.98765 }],
                ApiLostSeconds = null,
                ApiLostMarginSeconds = null,
                ApiBatches = [],
            };
            var results = withSamples.Results with { Phase0Warmup = warmup };
            var report = withSamples with { Results = results };
            var file = ReportFiles.Write(report);
            IReadOnlyList<WarmupBatchResult> expectedBatches = [new() { Units = 500, Seconds = 1.2346 }, new() { Units = 500, Seconds = 0.9877 }];

            var read = ReadBack(file);
            var loaded = Assert.IsType<Result<TestReport, string>.Success>(read).Value.Results.Phase0Warmup!;
            Assert.Equal(0.412, loaded.EventsLostSeconds);
            Assert.Equal(0.25, loaded.EventsLostMarginSeconds);
            Assert.Equal(expectedBatches, loaded.EventsBatches);
            Assert.Null(loaded.ApiLostSeconds);
            Assert.Empty(loaded.ApiBatches!);
            Assert.Null(loaded.WriteApiBatches);
        }

        [Fact]
        public void TheReportHasNoWarmup_HasNone()
        {
            var report = Reports.WithSamples();
            var file = ReportFiles.Write(report);

            var read = ReadBack(file);
            var loaded = Assert.IsType<Result<TestReport, string>.Success>(read).Value;
            Assert.Null(loaded.Results.Phase0Warmup);
        }

        [Fact]
        public void TheApiTestWasAborted_ReadsBackTheAbortAndItsReason()
        {
            var rounded = Reports.BuildRounded();
            var api = rounded.Results.Phase3Api with { WasAborted = true, AbortReason = "Aborting: 5 consecutive failures detected" };
            var results = rounded.Results with { Phase3Api = api };
            var report = rounded with { Results = results };
            var file = ReportFiles.Write(report);

            var read = ReadBack(file);
            var loaded = Assert.IsType<Result<TestReport, string>.Success>(read).Value;
            Assert.Equal(results, loaded.Results);
        }

        [Fact]
        public void TheWriteApiTestWasAborted_ReadsBackTheAbortAndItsReason()
        {
            var rounded = Reports.BuildRounded();
            var writeApi = rounded.Results.Phase3Api with { WasAborted = true, AbortReason = "the service is down", TotalRequests = 600 };
            var results = rounded.Results with { Phase4WriteApi = writeApi };
            var report = rounded with { Results = results };
            var file = ReportFiles.Write(report);

            var read = ReadBack(file);
            var loaded = Assert.IsType<Result<TestReport, string>.Success>(read).Value;
            Assert.Equal(results, loaded.Results);
        }
    }
}
