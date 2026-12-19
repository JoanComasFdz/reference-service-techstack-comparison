using System.Text.Json;
using JoanComasFdz.AssertingThat;

namespace PerformanceTester.Reporting.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions on the JSON files <see cref="ReportGenerator"/> wrote. Each one reads the files it checks.
/// </summary>
public static class ReportFilesAssertions
{
    private const string MainReport = "*testservice.json";
    private const string EventsThroughput = "*.events-throughput.json";

    /// <summary>
    /// Asserts that the folder holds exactly the eight report files of <paramref name="sanitizedName"/>'s run on
    /// <paramref name="testDate"/>: the main report and its seven metric files.
    /// </summary>
    public static AssertingThat<ReportFiles> AreTheEightFilesOf(
        this AssertingThat<ReportFiles> assertingThat,
        string sanitizedName,
        DateTime testDate)
    {
        var directory = assertingThat.InstanceToAssert.Directory;
        var prefix = $"test-report-{testDate:yyyyMMdd_HHmmss}-{sanitizedName}";
        string[] expectedFiles =
        [
            $"{prefix}.json",
            $"{prefix}.events-throughput.json",
            $"{prefix}.api-throughput.json",
            $"{prefix}.resource-metrics.json",
            $"{prefix}.system-metrics.json",
            $"{prefix}.rabbitmq-metrics.json",
            $"{prefix}.postgres-metrics.json",
            $"{prefix}.write-api-throughput.json",
        ];

        var files = Directory.GetFiles(directory);
        Assert.Equal(expectedFiles.Length, files.Length); // the PNG chart is ChartGenerator's
        var names = files.Select(Path.GetFileName);
        Assert.All(expectedFiles, expected => Assert.Contains(expected, names));
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the folder holds <paramref name="expectedCount"/> JSON files.
    /// </summary>
    public static AssertingThat<ReportFiles> HoldJsonFiles(
        this AssertingThat<ReportFiles> assertingThat,
        int expectedCount)
    {
        var jsonFiles = Directory.GetFiles(assertingThat.InstanceToAssert.Directory, "*.json");
        Assert.Equal(expectedCount, jsonFiles.Length);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that every JSON file's name contains <paramref name="sanitizedName"/>.
    /// </summary>
    public static AssertingThat<ReportFiles> AreAllNamedAfter(
        this AssertingThat<ReportFiles> assertingThat,
        string sanitizedName)
    {
        var jsonFiles = Directory.GetFiles(assertingThat.InstanceToAssert.Directory, "*.json");
        var names = jsonFiles.Select(Path.GetFileName);
        Assert.All(names, name => Assert.Contains(sanitizedName, name!));
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the main report gives the total runtime as <paramref name="expectedSeconds"/>.
    /// </summary>
    public static async Task RecordTheRuntimeAs(
        this AssertingThat<ReportFiles> assertingThat,
        double expectedSeconds)
    {
        var root = await ReadAsync(assertingThat, MainReport);
        Assert.Equal(expectedSeconds, root.GetProperty("total_runtime_seconds").GetDouble());
    }

    /// <summary>
    /// Asserts that the main report gives the publish throughput as <paramref name="expectedEventsPerSecond"/>.
    /// </summary>
    public static async Task RecordThePublishThroughputAs(
        this AssertingThat<ReportFiles> assertingThat,
        double expectedEventsPerSecond)
    {
        var root = await ReadAsync(assertingThat, MainReport);
        var publish = root.GetProperty("results").GetProperty("phase1_publish");
        Assert.Equal(expectedEventsPerSecond, publish.GetProperty("throughput_events_per_sec").GetDouble());
    }

    /// <summary>
    /// Asserts that the main report gives the API success percentage as <paramref name="expectedPercentage"/>.
    /// </summary>
    public static async Task RecordTheApiSuccessPercentageAs(
        this AssertingThat<ReportFiles> assertingThat,
        double expectedPercentage)
    {
        var root = await ReadAsync(assertingThat, MainReport);
        var api = root.GetProperty("results").GetProperty("phase3_api");
        Assert.Equal(expectedPercentage, api.GetProperty("success_percentage").GetDouble());
    }

    /// <summary>
    /// Asserts that the main report names its properties in snake_case, never in camelCase.
    /// </summary>
    public static async Task UseSnakeCaseNames(
        this AssertingThat<ReportFiles> assertingThat)
    {
        string[] snakeCase = ["\"test_date\"", "\"total_runtime_seconds\"", "\"phase_timestamps\"", "\"monitored_process\"", "\"throughput_events_per_sec\""];
        string[] camelCase = ["\"testDate\"", "\"totalRuntimeSeconds\""];

        var json = await ReadTextAsync(assertingThat, MainReport);
        Assert.All(snakeCase, name => Assert.Contains(name, json));
        Assert.All(camelCase, name => Assert.DoesNotContain(name, json));
    }

    /// <summary>
    /// Asserts that the main report indents with two spaces, and never with tabs.
    /// </summary>
    public static async Task IndentWithTwoSpaces(
        this AssertingThat<ReportFiles> assertingThat)
    {
        var json = await ReadTextAsync(assertingThat, MainReport);
        var lines = json.Split('\n');
        Assert.Contains(lines, line => line.StartsWith("  \"test_date\""));
        Assert.Contains(lines, line => line.StartsWith("    \"phase1_start\""));
        Assert.DoesNotContain("\t", json);
    }

    /// <summary>
    /// Asserts that the main report gives the test date as <paramref name="expected"/>.
    /// </summary>
    public static async Task DateTheTestAs(
        this AssertingThat<ReportFiles> assertingThat,
        string expected)
    {
        var root = await ReadAsync(assertingThat, MainReport);
        Assert.Equal(expected, root.GetProperty("test_date").GetString());
    }

    /// <summary>
    /// Asserts that the events throughput samples are timestamped in ISO 8601 with microseconds and no time zone
    /// (<c>2025-11-13T14:25:30.100000</c>), as the Python tester wrote them.
    /// </summary>
    public static async Task StampSamplesInIso8601(
        this AssertingThat<ReportFiles> assertingThat)
    {
        var root = await ReadAsync(assertingThat, EventsThroughput);
        var samples = root.GetProperty("samples").EnumerateArray();
        Assert.All(samples, sample => Assert.Matches(
            @"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{6}$",
            sample.GetProperty("timestamp").GetString()!));
    }

    /// <summary>
    /// Asserts that the events throughput summary gives <paramref name="avg"/> and <paramref name="min"/> events per
    /// second, and <paramref name="peak"/> when given, to two decimals.
    /// </summary>
    public static async Task SummariseEventThroughputAs(
        this AssertingThat<ReportFiles> assertingThat,
        double avg,
        double min,
        double? peak = null)
    {
        var root = await ReadAsync(assertingThat, EventsThroughput);
        var summary = root.GetProperty("summary");
        Assert.Equal(avg, summary.GetProperty("avg_events_per_second").GetDouble(), precision: 2);
        Assert.Equal(min, summary.GetProperty("min_events_per_second").GetDouble(), precision: 2);
        if (peak is { } expectedPeak)
        {
            Assert.Equal(expectedPeak, summary.GetProperty("peak_events_per_second").GetDouble(), precision: 2);
        }
    }

    /// <summary>
    /// Asserts that the <paramref name="metricFile"/> file (for example <c>events-throughput</c>) gives
    /// <paramref name="expectedMilliseconds"/> as its sampling interval.
    /// </summary>
    public static async Task SampleEvery(
        this AssertingThat<ReportFiles> assertingThat,
        string metricFile,
        int expectedMilliseconds)
    {
        var root = await ReadAsync(assertingThat, $"*.{metricFile}.json");
        Assert.Equal(expectedMilliseconds, root.GetProperty("sampling_interval_ms").GetInt32());
    }

    /// <summary>
    /// Asserts that the <paramref name="metricFile"/> file has no sampling interval: its samples are event-driven.
    /// </summary>
    public static async Task HaveNoSamplingIntervalIn(
        this AssertingThat<ReportFiles> assertingThat,
        string metricFile)
    {
        var root = await ReadAsync(assertingThat, $"*.{metricFile}.json");
        Assert.False(root.TryGetProperty("sampling_interval_ms", out _));
    }

    /// <summary>
    /// Asserts that the process samples have <c>memory_rss_mb</c> and <c>threads</c>, and no container
    /// <c>memory_mb</c>.
    /// </summary>
    public static async Task DescribeProcessSamplesWithRssAndThreads(
        this AssertingThat<ReportFiles> assertingThat)
    {
        var root = await ReadAsync(assertingThat, "*.resource-metrics.json");
        var samples = root.GetProperty("samples").EnumerateArray();
        Assert.All(samples, sample =>
        {
            Assert.True(sample.TryGetProperty("memory_rss_mb", out _), "Process metrics should have memory_rss_mb");
            Assert.True(sample.TryGetProperty("threads", out _), "Process metrics should have threads");
            Assert.False(sample.TryGetProperty("memory_mb", out _), "Process metrics should NOT have memory_mb");
        });
    }

    /// <summary>
    /// Asserts that the RabbitMQ container samples have <c>memory_mb</c>, and neither <c>threads</c> nor the process
    /// <c>memory_rss_mb</c>.
    /// </summary>
    public static async Task DescribeContainerSamplesWithMemoryOnly(
        this AssertingThat<ReportFiles> assertingThat)
    {
        var root = await ReadAsync(assertingThat, "*.rabbitmq-metrics.json");
        var samples = root.GetProperty("samples").EnumerateArray();
        Assert.All(samples, sample =>
        {
            Assert.True(sample.TryGetProperty("memory_mb", out _), "Container metrics should have memory_mb");
            Assert.False(sample.TryGetProperty("threads", out _), "Container metrics should NOT have threads");
            Assert.False(sample.TryGetProperty("memory_rss_mb", out _), "Container metrics should NOT have memory_rss_mb");
        });
    }

    private static async Task<string> ReadTextAsync(
        AssertingThat<ReportFiles> assertingThat,
        string pattern)
    {
        var path = Directory.GetFiles(assertingThat.InstanceToAssert.Directory, pattern).Single();
        return await File.ReadAllTextAsync(path);
    }

    private static async Task<JsonElement> ReadAsync(
        AssertingThat<ReportFiles> assertingThat,
        string pattern)
    {
        var json = await ReadTextAsync(assertingThat, pattern);
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }
}
