using System.Text.Json;
using JoanComasFdz.AssertingThat;

namespace PerformanceTester.Reporting.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions on the JSON file <see cref="ReportGenerator"/> wrote. Each one reads the file it checks.
/// </summary>
public static class ReportFilesAssertions
{
    private const string Report = "test-report-*.json";

    /// <summary>
    /// Asserts that the folder holds exactly the report file of <paramref name="sanitizedName"/>'s run on
    /// <paramref name="testDate"/>.
    /// </summary>
    public static AssertingThat<ReportFiles> IsTheFileOf(
        this AssertingThat<ReportFiles> assertingThat,
        string sanitizedName,
        DateTime testDate)
    {
        var directory = assertingThat.InstanceToAssert.Directory;
        string[] expected = [$"test-report-{testDate:yyyyMMdd_HHmmss}-{sanitizedName}.json"];

        var names = Directory.GetFiles(directory).Select(Path.GetFileName); // the PNG chart is ChartGenerator's
        Assert.Equal(expected, names);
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
    /// Asserts that the report gives the total runtime as <paramref name="expectedSeconds"/>.
    /// </summary>
    public static async Task RecordTheRuntimeAs(
        this AssertingThat<ReportFiles> assertingThat,
        double expectedSeconds)
    {
        var root = await ReadAsync(assertingThat, Report);
        Assert.Equal(expectedSeconds, root.GetProperty("total_runtime_seconds").GetDouble());
    }

    /// <summary>
    /// Asserts that the report gives the publish throughput as <paramref name="expectedEventsPerSecond"/>.
    /// </summary>
    public static async Task RecordThePublishThroughputAs(
        this AssertingThat<ReportFiles> assertingThat,
        double expectedEventsPerSecond)
    {
        var root = await ReadAsync(assertingThat, Report);
        var publish = root.GetProperty("results").GetProperty("phase1_publish");
        Assert.Equal(expectedEventsPerSecond, publish.GetProperty("throughput_events_per_sec").GetDouble());
    }

    /// <summary>
    /// Asserts that the report gives the API success percentage as <paramref name="expectedPercentage"/>.
    /// </summary>
    public static async Task RecordTheApiSuccessPercentageAs(
        this AssertingThat<ReportFiles> assertingThat,
        double expectedPercentage)
    {
        var root = await ReadAsync(assertingThat, Report);
        var api = root.GetProperty("results").GetProperty("phase3_api");
        Assert.Equal(expectedPercentage, api.GetProperty("success_percentage").GetDouble());
    }

    /// <summary>
    /// Asserts that the report names its properties in snake_case, never in camelCase.
    /// </summary>
    public static async Task UseSnakeCaseNames(
        this AssertingThat<ReportFiles> assertingThat)
    {
        string[] snakeCase = ["\"test_date\"", "\"total_runtime_seconds\"", "\"phase_timestamps\"", "\"monitored_process\"", "\"throughput_events_per_sec\""];
        string[] camelCase = ["\"testDate\"", "\"totalRuntimeSeconds\""];

        var json = await ReadTextAsync(assertingThat, Report);
        Assert.All(snakeCase, name => Assert.Contains(name, json));
        Assert.All(camelCase, name => Assert.DoesNotContain(name, json));
    }

    /// <summary>
    /// Asserts that the report indents with two spaces, and never with tabs.
    /// </summary>
    public static async Task IndentWithTwoSpaces(
        this AssertingThat<ReportFiles> assertingThat)
    {
        var json = await ReadTextAsync(assertingThat, Report);
        var lines = json.Split('\n');
        Assert.Contains(lines, line => line.StartsWith("  \"test_date\""));
        Assert.Contains(lines, line => line.StartsWith("    \"phase1_start\""));
        Assert.DoesNotContain("\t", json);
    }

    /// <summary>
    /// Asserts that the report gives the test date as <paramref name="expected"/>.
    /// </summary>
    public static async Task DateTheTestAs(
        this AssertingThat<ReportFiles> assertingThat,
        string expected)
    {
        var root = await ReadAsync(assertingThat, Report);
        Assert.Equal(expected, root.GetProperty("test_date").GetString());
    }

    /// <summary>
    /// Asserts that the events throughput samples are timestamped in ISO 8601 with microseconds and no time zone
    /// (<c>2025-11-13T14:25:30.100000</c>), as the Python tester wrote them.
    /// </summary>
    public static async Task StampSamplesInIso8601(
        this AssertingThat<ReportFiles> assertingThat)
    {
        var root = await ReadAsync(assertingThat, Report);
        var samples = root.GetProperty("events_throughput_samples").EnumerateArray();
        Assert.All(samples, sample => Assert.Matches(
            @"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{6}$",
            sample.GetProperty("timestamp").GetString()!));
    }

    /// <summary>
    /// Asserts that the process samples have <c>memory_rss_mb</c> and <c>threads</c>, and no container
    /// <c>memory_mb</c>.
    /// </summary>
    public static async Task DescribeProcessSamplesWithRssAndThreads(
        this AssertingThat<ReportFiles> assertingThat)
    {
        var root = await ReadAsync(assertingThat, Report);
        var samples = root.GetProperty("process_resource_samples").EnumerateArray();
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
        var root = await ReadAsync(assertingThat, Report);
        var samples = root.GetProperty("rabbit_mq_resource_samples").EnumerateArray();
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
