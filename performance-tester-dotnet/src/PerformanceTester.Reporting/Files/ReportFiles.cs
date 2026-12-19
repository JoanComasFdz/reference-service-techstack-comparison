using System.Globalization;
using System.Text.Json;
using PerformanceTester.Functional;
using PerformanceTester.Reporting.Summaries;

namespace PerformanceTester.Reporting.Files;

/// <summary>
/// The eight files of a test's report, and the report read back from them. A main file
/// (<c>test-report-{timestamp}-{service}.json</c>) and seven supplementary files next to it, one per series of samples,
/// each with its summary. Values are rounded as the original Python tester rounded them.
/// </summary>
internal static class ReportFiles
{
    /// <summary>The suffixes of the supplementary files, in the order they are written.</summary>
    public static readonly IReadOnlyList<string> SupplementarySuffixes =
    [
        "events-throughput",
        "api-throughput",
        "resource-metrics",
        "system-metrics",
        "rabbitmq-metrics",
        "postgres-metrics",
        "write-api-throughput",
    ];

    private const string TestDateFormat = "yyyy-MM-dd HH:mm:ss";
    // The intervals the producers aim for, written when a series has fewer than two samples to measure one from.
    private const int EventsSamplingIntervalMs = 500;
    private const int ApiSamplingIntervalMs = 1000;
    private const int ResourceSamplingIntervalMs = 500;
    private const string DefaultRabbitMqContainer = "performancetest-rabbitmq";
    private const string DefaultPostgresContainer = "performancetest-postgres";

    /// <summary>
    /// The files' common name: <c>test-report-{yyyyMMdd_HHmmss}-{service}</c>, with the service's name made safe for a
    /// file name.
    /// </summary>
    public static string BaseName(TestReport report)
    {
        var timestamp = report.TestDate.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
        var service = ReportFileName.Sanitize(report.MonitoredProcess.Name);
        return $"test-report-{timestamp}-{service}";
    }

    /// <summary>
    /// Whether <paramref name="fileName"/> is a main report file, not one of the supplementary files next to it.
    /// </summary>
    public static bool IsMainReport(string fileName) =>
        fileName.StartsWith("test-report-", StringComparison.Ordinal)
        && fileName.EndsWith(".json", StringComparison.Ordinal)
        && !SupplementarySuffixes.Any(suffix => fileName.EndsWith($".{suffix}.json", StringComparison.Ordinal));

    /// <summary>
    /// The eight files for <paramref name="report"/>: the main file first.
    /// </summary>
    public static IReadOnlyList<ReportFile> Write(TestReport report)
    {
        var baseName = BaseName(report);
        var testDate = report.TestDate.ToString(TestDateFormat, CultureInfo.InvariantCulture);
        var main = Main(report, testDate);
        var eventsThroughput = EventsThroughput(report, testDate);
        var apiThroughput = ApiThroughput(report.ApiThroughputSamples, testDate);
        var writeApiThroughput = ApiThroughput(report.WriteApiThroughputSamples, testDate);
        var processResources = ProcessResources(report, testDate);
        var systemMetrics = SystemMetrics(report, testDate);
        var rabbitMqInfo = report.RabbitMqContainerInfo ?? DefaultContainer(DefaultRabbitMqContainer);
        var rabbitMq = Container(report, testDate, rabbitMqInfo, report.RabbitMqResourceSamples);
        var postgresInfo = report.PostgresContainerInfo ?? DefaultContainer(DefaultPostgresContainer);
        var postgres = Container(report, testDate, postgresInfo, report.PostgresResourceSamples);
        return
        [
            File($"{baseName}.json", main),
            File($"{baseName}.events-throughput.json", eventsThroughput),
            File($"{baseName}.api-throughput.json", apiThroughput),
            File($"{baseName}.resource-metrics.json", processResources),
            File($"{baseName}.system-metrics.json", systemMetrics),
            File($"{baseName}.rabbitmq-metrics.json", rabbitMq),
            File($"{baseName}.postgres-metrics.json", postgres),
            File($"{baseName}.write-api-throughput.json", writeApiThroughput),
        ];
    }

    /// <summary>
    /// The report read back from its main file and its supplementary files, or why it couldn't be. The throughput, process
    /// and system files are needed; the container files and the write API file are optional (a report without one has
    /// none of its samples: reports from before the write test have no write API file).
    /// Its text is cleaned (<see cref="ReportText.Clean"/>): a file someone edited can't put a line break in a name.
    /// </summary>
    /// <param name="mainName">The main file's name, for the failure.</param>
    /// <param name="mainJson">The main file.</param>
    /// <param name="supplementaryJson">The supplementary files' text, by suffix.</param>
    public static Result<TestReport, string> Read(string mainName, string mainJson, IReadOnlyDictionary<string, string> supplementaryJson)
    {
        var read = Combine(mainName, mainJson, supplementaryJson);
        return read.Select(ReportText.Clean);
    }

    private static Result<TestReport, string> Combine(string mainName, string mainJson, IReadOnlyDictionary<string, string> supplementaryJson) =>
        from main in Deserialize<TestReport>(mainName, mainJson)
        from events in Supplementary<EventsThroughputReportJson>(mainName, "events-throughput", supplementaryJson)
        from api in Supplementary<ApiThroughputReportJson>(mainName, "api-throughput", supplementaryJson)
        from writeApi in Optional<ApiThroughputReportJson>(mainName, "write-api-throughput", supplementaryJson)
        from process in Supplementary<ProcessResourceReportJson>(mainName, "resource-metrics", supplementaryJson)
        from system in Supplementary<SystemMetricsReportJson>(mainName, "system-metrics", supplementaryJson)
        from rabbitMq in OptionalContainer(mainName, "rabbitmq-metrics", supplementaryJson)
        from postgres in OptionalContainer(mainName, "postgres-metrics", supplementaryJson)
        select main with
        {
            EventsThroughputSamples = events.Samples.Select(EventSample).ToArray(),
            ApiThroughputSamples = api.Samples.Select(ApiSample).ToArray(),
            WriteApiThroughputSamples = writeApi.Match(file => file.Value.Samples.Select(ApiSample).ToArray(), none => []),
            ProcessResourceSamples = process.Samples,
            SystemResourceSamples = system.Samples,
            RabbitMqResourceSamples = rabbitMq.Match(container => container.Value.Samples, none => []),
            RabbitMqContainerInfo = rabbitMq.Match<ContainerInfo?>(container => container.Value.ContainerInfo, none => null),
            PostgresResourceSamples = postgres.Match(container => container.Value.Samples, none => []),
            PostgresContainerInfo = postgres.Match<ContainerInfo?>(container => container.Value.ContainerInfo, none => null),
        };

    // ---- Writing ----

    private static ReportFile File<T>(string name, T content)
    {
        var json = JsonSerializer.Serialize(content, ReportJson.Writing);
        return new ReportFile(name, json);
    }

    private static ContainerInfo DefaultContainer(string name) => new() { Name = name, Id = "unknown" };

    private static MainReportJson Main(TestReport report, string testDate)
    {
        var phases = report.PhaseTimestamps;
        var phaseTimestamps = new PhaseTimestamps
        {
            Phase1Start = Math.Round(phases.Phase1Start, 3),
            Phase1End = Math.Round(phases.Phase1End, 3),
            Phase2Start = Math.Round(phases.Phase2Start, 3),
            Phase2End = Math.Round(phases.Phase2End, 3),
            Phase3Start = Math.Round(phases.Phase3Start, 3),
            Phase3End = Math.Round(phases.Phase3End, 3),
            Phase4Start = RoundedOrNull(phases.Phase4Start, 3),
            Phase4End = RoundedOrNull(phases.Phase4End, 3),
        };
        var results = Results(report.Results);
        return new MainReportJson
        {
            TestDateFormatted = testDate,
            TotalRuntimeSeconds = Math.Round(report.TotalRuntimeSeconds, 3),
            System = report.System,
            PhaseTimestamps = phaseTimestamps,
            MonitoredProcess = report.MonitoredProcess,
            Configuration = report.Configuration,
            Results = results,
        };
    }

    /// <summary>
    /// The results, rounded. Built with <c>with</c> so every field the rounding doesn't touch is kept: the warmup and
    /// an API test's abort are written as they were measured.
    /// </summary>
    private static TestResults Results(TestResults results)
    {
        var publish = results.Phase1Publish with
        {
            DurationSeconds = Math.Round(results.Phase1Publish.DurationSeconds, 3),
            ThroughputEventsPerSec = Math.Round(results.Phase1Publish.ThroughputEventsPerSec, 2),
        };
        var consume = results.Phase2Consume with
        {
            DurationSeconds = Math.Round(results.Phase2Consume.DurationSeconds, 3),
            ThroughputEventsPerSec = Math.Round(results.Phase2Consume.ThroughputEventsPerSec, 2),
        };
        var warmup = results.Phase0Warmup is { } measured ? RoundedWarmup(measured) : null;
        var api = RoundedApi(results.Phase3Api);
        var writeApi = results.Phase4WriteApi is { } write ? RoundedApi(write) : null;
        return results with
        {
            Phase0Warmup = warmup,
            Phase1Publish = publish,
            Phase2Consume = consume,
            Phase3Api = api,
            Phase4WriteApi = writeApi,
        };
    }

    /// <summary>
    /// The median time between consecutive samples, in whole milliseconds: what the series was really sampled at, which
    /// can be slower than the producer aims for (the Windows host's system metrics take about 2.5 s a sample). With
    /// fewer than two samples there is nothing to measure, so it is <paramref name="nominalMs"/>.
    /// </summary>
    private static int SamplingIntervalMs(IEnumerable<double> elapsedSeconds, int nominalMs)
    {
        var times = elapsedSeconds.Order().ToList();
        var later = times.Skip(1);
        var gaps = times.Zip(later, (first, second) => second - first).Order().ToList();
        if (gaps.Count == 0)
        {
            return nominalMs;
        }

        var middle = gaps.Count / 2;
        var median = gaps.Count % 2 == 1 ? gaps[middle] : (gaps[middle - 1] + gaps[middle]) / 2;
        return (int)Math.Round(median * 1000, MidpointRounding.AwayFromZero);
    }

    private static double? RoundedOrNull(double? value, int decimals) => value is { } known ? Math.Round(known, decimals) : null;

    private static WarmupResults RoundedWarmup(WarmupResults warmup) => warmup with
    {
        EventsSeconds = Math.Round(warmup.EventsSeconds, 3),
        ApiSeconds = Math.Round(warmup.ApiSeconds, 3),
        WriteApiSeconds = Math.Round(warmup.WriteApiSeconds, 3),
    };

    private static ApiResults RoundedApi(ApiResults api) => api with
    {
        DurationSeconds = Math.Round(api.DurationSeconds, 3),
        ThroughputCallsPerSec = Math.Round(api.ThroughputCallsPerSec, 2),
        SuccessPercentage = Math.Round(api.SuccessPercentage, 1),
        ErrorPercentage = Math.Round(api.ErrorPercentage, 1),
        AvgResponseTimeMs = RoundedOrNull(api.AvgResponseTimeMs, 3),
        P95ResponseTimeMs = RoundedOrNull(api.P95ResponseTimeMs, 3),
        P99ResponseTimeMs = RoundedOrNull(api.P99ResponseTimeMs, 3),
    };

    private static EventsThroughputReportJson EventsThroughput(TestReport report, string testDate)
    {
        var samples = report.EventsThroughputSamples;
        var summary = SampleStatistics.CalculateThroughputSummary(samples, sample => sample.Rate, sample => sample.CumulativeCount);
        var summaryJson = new EventsThroughputSummaryJson
        {
            AvgEventsPerSecond = summary.AvgRate,
            PeakEventsPerSecond = summary.PeakRate,
            MinEventsPerSecond = summary.MinRate,
            StdDevEventsPerSecond = summary.StdDevRate,
            CvEventsPerSecond = summary.CvRate,
            AvgResponseTimeMs = summary.AvgResponseTimeMs,
            TotalSamples = summary.TotalSamples,
            TotalEvents = summary.TotalCount,
        };
        var elapsed = samples.Select(sample => sample.ElapsedSeconds);
        var interval = SamplingIntervalMs(elapsed, EventsSamplingIntervalMs);
        return new EventsThroughputReportJson
        {
            TestDateFormatted = testDate,
            SamplingIntervalMs = interval,
            Samples = samples.Select(EventSampleJson).ToList(),
            Summary = summaryJson,
        };
    }

    private static ThroughputSampleJson EventSampleJson(ThroughputMetricSample sample) => new()
    {
        Timestamp = sample.Timestamp,
        ElapsedSeconds = Math.Round(sample.ElapsedSeconds, 3),
        EventsPerSecond = Math.Round(sample.Rate, 2),
        TotalEvents = sample.CumulativeCount,
    };

    private static ApiThroughputReportJson ApiThroughput(IReadOnlyList<ThroughputMetricSample> samples, string testDate)
    {
        var summary = SampleStatistics.CalculateThroughputSummary(samples, sample => sample.Rate, sample => sample.CumulativeCount);
        var summaryJson = new ApiThroughputSummaryJson
        {
            AvgCallsPerSecond = summary.AvgRate,
            PeakCallsPerSecond = summary.PeakRate,
            MinCallsPerSecond = summary.MinRate,
            StdDevCallsPerSecond = summary.StdDevRate,
            CvCallsPerSecond = summary.CvRate,
            AvgResponseTimeMs = summary.AvgResponseTimeMs,
            TotalSamples = summary.TotalSamples,
            TotalCalls = summary.TotalCount,
        };
        var elapsed = samples.Select(sample => sample.ElapsedSeconds);
        var interval = SamplingIntervalMs(elapsed, ApiSamplingIntervalMs);
        return new ApiThroughputReportJson
        {
            TestDateFormatted = testDate,
            SamplingIntervalMs = interval,
            Samples = samples.Select(ApiSampleJson).ToList(),
            Summary = summaryJson,
        };
    }

    private static ApiThroughputSampleJson ApiSampleJson(ThroughputMetricSample sample) => new()
    {
        Timestamp = sample.Timestamp,
        ElapsedSeconds = Math.Round(sample.ElapsedSeconds, 3),
        TotalCalls = sample.CumulativeCount,
        CallsPerSecond = Math.Round(sample.Rate, 2),
    };

    private static ProcessResourceReportJson ProcessResources(TestReport report, string testDate)
    {
        var samples = report.ProcessResourceSamples;
        var measured = MeasuredWindow.Samples(report, samples, sample => sample.ElapsedSeconds);
        var cpuValues = measured.Select(sample => sample.CpuPercent).ToList();
        var memoryValues = measured.Select(sample => sample.MemoryRssMb).ToList();
        var cpu = SampleStatistics.CalculateResourceSummary(cpuValues, "%");
        var memory = SampleStatistics.CalculateResourceSummary(memoryValues, "MB");
        var process = new ProcessInfoJson
        {
            Pid = report.MonitoredProcess.Pid,
            Name = report.MonitoredProcess.Name,
            Port = report.MonitoredProcess.Port,
        };
        var summary = new ProcessResourceSummaryJson
        {
            AvgCpuPercent = cpu.Avg,
            PeakCpuPercent = cpu.Max,
            AvgMemoryRssMb = memory.Avg,
            PeakMemoryRssMb = memory.Max,
            TotalSamples = samples.Count,
        };
        var elapsed = samples.Select(sample => sample.ElapsedSeconds);
        var interval = SamplingIntervalMs(elapsed, ResourceSamplingIntervalMs);
        return new ProcessResourceReportJson
        {
            TestDateFormatted = testDate,
            ProcessInfo = process,
            SamplingIntervalMs = interval,
            Samples = samples.Select(ProcessSampleJson).ToList(),
            Summary = summary,
        };
    }

    private static ProcessResourceSample ProcessSampleJson(ProcessResourceSample sample) => new()
    {
        Timestamp = sample.Timestamp,
        ElapsedSeconds = Math.Round(sample.ElapsedSeconds, 3),
        CpuPercent = Math.Round(sample.CpuPercent, 2),
        MemoryRssMb = Math.Round(sample.MemoryRssMb, 2),
        Threads = sample.Threads,
    };

    private static SystemMetricsReportJson SystemMetrics(TestReport report, string testDate)
    {
        var samples = report.SystemResourceSamples;
        var measured = MeasuredWindow.Samples(report, samples, sample => sample.ElapsedSeconds);
        var cpuValues = measured.Select(sample => sample.CpuPercent).ToList();
        var memoryUsedValues = measured.Select(sample => sample.MemoryUsedMb).ToList();
        var memoryPercentValues = measured.Select(sample => sample.MemoryPercent).ToList();
        var cpu = SampleStatistics.CalculateResourceSummary(cpuValues, "%");
        var memoryUsed = SampleStatistics.CalculateResourceSummary(memoryUsedValues, "MB");
        var memoryPercent = SampleStatistics.CalculateResourceSummary(memoryPercentValues, "%");
        var summary = new SystemMetricsSummaryJson
        {
            AvgCpuPercent = cpu.Avg,
            PeakCpuPercent = cpu.Max,
            MinCpuPercent = cpu.Min,
            AvgMemoryUsedMb = memoryUsed.Avg,
            PeakMemoryUsedMb = memoryUsed.Max,
            AvgMemoryPercent = memoryPercent.Avg,
            PeakMemoryPercent = memoryPercent.Max,
            TotalSamples = samples.Count,
        };
        var elapsed = samples.Select(sample => sample.ElapsedSeconds);
        var interval = SamplingIntervalMs(elapsed, ResourceSamplingIntervalMs);
        return new SystemMetricsReportJson
        {
            TestDateFormatted = testDate,
            CpuCount = report.System.Cpu.LogicalProcessors,
            SamplingIntervalMs = interval,
            Samples = samples.Select(SystemSampleJson).ToList(),
            Summary = summary,
            IsWsl2 = report.System.WslVersion == "WSL2",
        };
    }

    private static SystemResourceSample SystemSampleJson(SystemResourceSample sample) => new()
    {
        Timestamp = sample.Timestamp,
        ElapsedSeconds = Math.Round(sample.ElapsedSeconds, 3),
        CpuPercent = Math.Round(sample.CpuPercent, 2),
        MemoryUsedMb = Math.Round(sample.MemoryUsedMb, 2),
        MemoryTotalMb = Math.Round(sample.MemoryTotalMb, 2),
        MemoryPercent = Math.Round(sample.MemoryPercent, 2),
    };

    private static ContainerMetricsReportJson Container(TestReport report, string testDate, ContainerInfo container, IReadOnlyList<ContainerResourceSample> samples)
    {
        var measured = MeasuredWindow.Samples(report, samples, sample => sample.ElapsedSeconds);
        var cpuValues = measured.Select(sample => sample.CpuPercent).ToList();
        var memoryValues = measured.Select(sample => sample.MemoryMb).ToList();
        var cpu = SampleStatistics.CalculateResourceSummary(cpuValues, "%");
        var memory = SampleStatistics.CalculateResourceSummary(memoryValues, "MB");
        var summary = new ContainerResourceSummaryJson
        {
            AvgCpuPercent = cpu.Avg,
            PeakCpuPercent = cpu.Max,
            AvgMemoryMb = memory.Avg,
            PeakMemoryMb = memory.Max,
            TotalSamples = samples.Count,
        };
        return new ContainerMetricsReportJson
        {
            TestDateFormatted = testDate,
            ContainerInfo = container,
            Samples = samples.Select(ContainerSampleJson).ToList(),
            Summary = summary,
        };
    }

    private static ContainerResourceSample ContainerSampleJson(ContainerResourceSample sample) => new()
    {
        Timestamp = sample.Timestamp,
        ElapsedSeconds = Math.Round(sample.ElapsedSeconds, 3),
        CpuPercent = Math.Round(sample.CpuPercent, 2),
        MemoryMb = Math.Round(sample.MemoryMb, 2),
    };

    // ---- Reading ----

    private static Result<T, string> Supplementary<T>(string mainName, string suffix, IReadOnlyDictionary<string, string> supplementaryJson)
    {
        var name = mainName.Replace(".json", $".{suffix}.json", StringComparison.Ordinal);
        return supplementaryJson.TryGetValue(suffix, out var json)
            ? Deserialize<T>(name, json)
            : new Result<T, string>.Failure($"{name} is missing");
    }

    private static Result<Option<ContainerMetricsReportJson>, string> OptionalContainer(
        string mainName,
        string suffix,
        IReadOnlyDictionary<string, string> supplementaryJson) =>
        Optional<ContainerMetricsReportJson>(mainName, suffix, supplementaryJson);

    private static Result<Option<T>, string> Optional<T>(
        string mainName,
        string suffix,
        IReadOnlyDictionary<string, string> supplementaryJson)
    {
        if (!supplementaryJson.ContainsKey(suffix))
        {
            var none = new Option<T>.None();
            return new Result<Option<T>, string>.Success(none);
        }

        return Supplementary<T>(mainName, suffix, supplementaryJson)
            .Select<T, string, Option<T>>(file => new Option<T>.Some(file));
    }

    private static Result<T, string> Deserialize<T>(string name, string json)
    {
        try
        {
            var content = JsonSerializer.Deserialize<T>(json, ReportJson.Reading);
            return content is null
                ? new Result<T, string>.Failure($"{name} is empty")
                : new Result<T, string>.Success(content);
        }
        catch (JsonException ex)
        {
            return new Result<T, string>.Failure($"{name} isn't a valid report file: {ex.Message}");
        }
    }

    private static ThroughputMetricSample EventSample(ThroughputSampleJson sample) => new()
    {
        Timestamp = sample.Timestamp,
        ElapsedSeconds = sample.ElapsedSeconds,
        Rate = sample.EventsPerSecond,
        CumulativeCount = sample.TotalEvents,
    };

    private static ThroughputMetricSample ApiSample(ApiThroughputSampleJson sample) => new()
    {
        Timestamp = sample.Timestamp,
        ElapsedSeconds = sample.ElapsedSeconds,
        Rate = sample.CallsPerSecond,
        CumulativeCount = sample.TotalCalls,
    };
}
