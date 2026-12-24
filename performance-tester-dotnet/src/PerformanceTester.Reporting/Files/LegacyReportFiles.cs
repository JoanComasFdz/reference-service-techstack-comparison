using System.Text.Json.Nodes;
using PerformanceTester.Functional;

namespace PerformanceTester.Reporting.Files;

/// <summary>
/// Reads a report written before it was one file (up to Dec 2026, as in <c>results/</c>): a main file with the run and
/// seven supplementary files next to it, <c>test-report-{timestamp}-{service}.{suffix}.json</c>, one per series of
/// samples. Only their samples and container names are read; the summaries and intervals they also hold are left out,
/// as the comparison and the chart compute them from the samples.
/// </summary>
internal static class LegacyReportFiles
{
    /// <summary>The suffixes of the supplementary files.</summary>
    public static readonly IReadOnlyList<string> Suffixes =
    [
        "events-throughput",
        "api-throughput",
        "resource-metrics",
        "system-metrics",
        "rabbitmq-metrics",
        "postgres-metrics",
        "write-api-throughput",
    ];

    /// <summary>Whether <paramref name="fileName"/> is a supplementary file of a legacy report.</summary>
    public static bool IsSupplementary(string fileName) =>
        Suffixes.Any(suffix => fileName.EndsWith($".{suffix}.json", StringComparison.Ordinal));

    /// <summary>
    /// <paramref name="main"/>, read from the legacy main file <paramref name="mainName"/>, with the samples of its
    /// supplementary files. The throughput, process and system files are needed; the container files and the write API
    /// file are optional (a report without one has none of its samples: reports from before the write test have no
    /// write API file).
    /// </summary>
    /// <param name="mainName">The main file's name, for the failure.</param>
    /// <param name="main">The report the main file holds, without samples.</param>
    /// <param name="files">The supplementary files' text, by suffix.</param>
    public static Result<TestReport, string> Read(string mainName, TestReport main, IReadOnlyDictionary<string, string> files) =>
        from events in ParseRequired(mainName, "events-throughput", files)
        from api in ParseRequired(mainName, "api-throughput", files)
        from writeApi in ParseOptional(mainName, "write-api-throughput", files)
        from process in ParseRequired(mainName, "resource-metrics", files)
        from system in ParseRequired(mainName, "system-metrics", files)
        from rabbitMq in ParseOptional(mainName, "rabbitmq-metrics", files)
        from postgres in ParseOptional(mainName, "postgres-metrics", files)
        from eventSamples in ParseSamples<LegacyThroughputSample>(events)
        from apiSamples in ParseSamples<LegacyThroughputSample>(api)
        from writeApiSamples in ParseSamples<LegacyThroughputSample>(writeApi)
        from processSamples in ParseSamples<ProcessResourceSample>(process)
        from systemSamples in ParseSamples<SystemResourceSample>(system)
        from rabbitMqSamples in ParseSamples<ContainerResourceSample>(rabbitMq)
        from rabbitMqInfo in ParseContainerInfo(rabbitMq)
        from postgresSamples in ParseSamples<ContainerResourceSample>(postgres)
        from postgresInfo in ParseContainerInfo(postgres)
        select main with
        {
            EventsThroughputSamples = [.. eventSamples.Select(sample => sample.ToEventSample())],
            ApiThroughputSamples = [.. apiSamples.Select(sample => sample.ToApiSample())],
            WriteApiThroughputSamples = [.. writeApiSamples.Select(sample => sample.ToApiSample())],
            ProcessResourceSamples = processSamples,
            SystemResourceSamples = systemSamples,
            RabbitMqResourceSamples = rabbitMqSamples,
            RabbitMqContainerInfo = rabbitMqInfo,
            PostgresResourceSamples = postgresSamples,
            PostgresContainerInfo = postgresInfo,
        };

    private static Result<LegacyFile?, string> ParseRequired(string mainName, string suffix, IReadOnlyDictionary<string, string> files)
    {
        return files.ContainsKey(suffix)
            ? ParseOptional(mainName, suffix, files)
            : new Result<LegacyFile?, string>.Failure($"{ToSupplementaryName(mainName, suffix)} is missing");
    }

    private static Result<LegacyFile?, string> ParseOptional(string mainName, string suffix, IReadOnlyDictionary<string, string> files)
    {
        if (!files.TryGetValue(suffix, out var json))
        {
            return new Result<LegacyFile?, string>.Success(null);
        }

        var name = ToSupplementaryName(mainName, suffix);
        return ReportFiles.Parse(name, json).Select<JsonObject, string, LegacyFile?>(node => new LegacyFile(name, node));
    }

    /// <summary>The name of a legacy supplementary file: the main file's name with the suffix before its extension.</summary>
    public static string ToSupplementaryName(string mainName, string suffix)
    {
        return $"{Path.GetFileNameWithoutExtension(mainName)}.{suffix}.json";
    }

    // A file's samples; none when the file isn't there.
    private static Result<IReadOnlyList<T>, string> ParseSamples<T>(LegacyFile? file)
    {
        return file is null
            ? new Result<IReadOnlyList<T>, string>.Success([])
            : ReportFiles.Deserialize<List<T>>(file.Name, file.Node["samples"]).Select<List<T>, string, IReadOnlyList<T>>(samples => samples);
    }

    // A container file's container; none when the file isn't there.
    private static Result<ContainerInfo?, string> ParseContainerInfo(LegacyFile? file)
    {
        return file is null
            ? new Result<ContainerInfo?, string>.Success(null)
            : ReportFiles.Deserialize<ContainerInfo>(file.Name, file.Node["container_info"]).Select<ContainerInfo, string, ContainerInfo?>(info => info);
    }

    private sealed record LegacyFile(string Name, JsonObject Node);

    /// <summary>A throughput sample as the events and API files kept it, each with its own names.</summary>
    private sealed record LegacyThroughputSample
    {
        public required DateTime Timestamp { get; init; }

        public required double ElapsedSeconds { get; init; }

        public double EventsPerSecond { get; init; }

        public int TotalEvents { get; init; }

        public double CallsPerSecond { get; init; }

        public int TotalCalls { get; init; }

        public ThroughputMetricSample ToEventSample() => new()
        {
            Timestamp = Timestamp,
            ElapsedSeconds = ElapsedSeconds,
            Rate = EventsPerSecond,
            CumulativeCount = TotalEvents,
        };

        public ThroughputMetricSample ToApiSample() => new()
        {
            Timestamp = Timestamp,
            ElapsedSeconds = ElapsedSeconds,
            Rate = CallsPerSecond,
            CumulativeCount = TotalCalls,
        };
    }
}
