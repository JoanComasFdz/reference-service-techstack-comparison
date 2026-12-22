using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Recordings;
using PerformanceTester.Infrastructure.ValueObjects;
using Xunit;

namespace PerformanceTester.ProcessMonitoring.IntegrationTests.Infrastructure;

/// <summary>
/// Custom assertion extensions for ProcessMonitoring integration tests, on the <see cref="ProcessMonitoring"/> facade:
/// what its start returned, and the samples its stops returned.
/// Uses AssertingThat pattern for fluent chaining with xUnit Assert methods internally.
/// </summary>
public static class ProcessMonitoringAssertions
{
    /// <summary>
    /// Asserts that the start is a failure that names <paramref name="processId"/>.
    /// </summary>
    /// <returns>The asserting instance for fluent chaining.</returns>
    public static AssertingThat<ProcessMonitoring> HasFailedToStartFor(
        this AssertingThat<ProcessMonitoring> assertingThat,
        ProcessId processId)
    {
        var failure = Assert.IsType<Result<Recording<IReadOnlyList<ProcessMetrics>>, string>.Failure>(assertingThat.InstanceToAssert.Started);
        var pid = processId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Assert.Contains(pid, failure.Error, StringComparison.Ordinal);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that process metrics were collected.
    /// </summary>
    /// <returns>The asserting instance for fluent chaining.</returns>
    public static AssertingThat<ProcessMonitoring> HasCollectedMetrics(
        this AssertingThat<ProcessMonitoring> assertingThat)
    {
        Assert.NotEmpty(assertingThat.InstanceToAssert.Samples);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that at least the specified number of metrics were collected.
    /// </summary>
    /// <param name="assertingThat">The asserting instance.</param>
    /// <param name="minimumCount">Minimum expected metric count.</param>
    /// <returns>The asserting instance for fluent chaining.</returns>
    public static AssertingThat<ProcessMonitoring> HasAtLeastMetrics(
        this AssertingThat<ProcessMonitoring> assertingThat,
        int minimumCount)
    {
        var metrics = assertingThat.InstanceToAssert.Samples;
        Assert.True(
            metrics.Count >= minimumCount,
            $"Expected at least {minimumCount} metrics, but found {metrics.Count}");
        return assertingThat;
    }

    /// <summary>
    /// Asserts that all metrics have valid data (non-negative values, matching process ID).
    /// </summary>
    /// <param name="assertingThat">The asserting instance.</param>
    /// <param name="expectedProcessId">Expected process ID in all metrics.</param>
    /// <returns>The asserting instance for fluent chaining.</returns>
    public static AssertingThat<ProcessMonitoring> HasValidMetrics(
        this AssertingThat<ProcessMonitoring> assertingThat,
        ProcessId expectedProcessId)
    {
        var metrics = assertingThat.InstanceToAssert.Samples;
        Assert.NotEmpty(metrics);
        foreach (var metric in metrics)
        {
            // A non-empty name and a non-negative CPU percentage are guaranteed by their types.
            Assert.Equal(expectedProcessId, metric.ProcessId);
            Assert.True(metric.MemoryMB > 0,
                $"Memory must be positive: {metric.MemoryMB}");
            Assert.True(metric.ThreadCount > 0,
                $"Thread count must be positive: {metric.ThreadCount}");
        }

        return assertingThat;
    }

    /// <summary>
    /// Asserts that the samples are in chronological order, as recorded.
    /// </summary>
    /// <returns>The asserting instance for fluent chaining.</returns>
    public static AssertingThat<ProcessMonitoring> HasChronologicalTimestamps(
        this AssertingThat<ProcessMonitoring> assertingThat)
    {
        var metrics = assertingThat.InstanceToAssert.Samples;
        for (int i = 0; i < metrics.Count - 1; i++)
        {
            Assert.True(
                metrics[i].Timestamp <= metrics[i + 1].Timestamp,
                $"Timestamps not in chronological order at index {i}");
        }

        return assertingThat;
    }

    /// <summary>
    /// Asserts that the monitor recorded twice, and that the second recording has only its own samples, all taken
    /// after the first recording stopped.
    /// </summary>
    /// <returns>The asserting instance for fluent chaining.</returns>
    public static AssertingThat<ProcessMonitoring> HasRecordedTwiceApart(
        this AssertingThat<ProcessMonitoring> assertingThat)
    {
        var stops = assertingThat.InstanceToAssert.Stops;
        Assert.Equal(2, stops.Count);
        Assert.NotEmpty(stops[0]);
        Assert.NotEmpty(stops[1]);
        var endOfFirst = stops[0].Max(sample => sample.Timestamp);
        Assert.All(stops[1], sample => Assert.True(sample.Timestamp > endOfFirst));
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the recording was stopped twice, and both stops returned the same samples.
    /// </summary>
    /// <returns>The asserting instance for fluent chaining.</returns>
    public static AssertingThat<ProcessMonitoring> HasStoppedTwiceWithTheSameSamples(
        this AssertingThat<ProcessMonitoring> assertingThat)
    {
        var stops = assertingThat.InstanceToAssert.Stops;
        Assert.Equal(2, stops.Count);
        Assert.Same(stops[0], stops[1]);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that ProcessId.Parse rejects an invalid process ID value.
    /// With value objects, invalid states are unrepresentable — validation happens at the boundary.
    /// </summary>
    /// <param name="assertingThat">The asserting instance.</param>
    /// <param name="invalidProcessId">The invalid process ID that should be rejected.</param>
    /// <returns>The asserting instance for fluent chaining.</returns>
    public static AssertingThat<ProcessMonitoringSystem> RejectsInvalidProcessId(
        this AssertingThat<ProcessMonitoringSystem> assertingThat,
        int invalidProcessId)
    {
        var result = ProcessId.Parse(invalidProcessId);
        result.Match(
            success: _ => Assert.Fail(
                $"Expected ProcessId.Parse({invalidProcessId}) to return Failure, but it succeeded"),
            failure: _ => { });

        return assertingThat;
    }

    /// <summary>
    /// Asserts that the last two CPU time reads succeeded, and that the second is at least
    /// <paramref name="minimumGrowth"/> more than the first.
    /// </summary>
    /// <returns>The asserting instance for fluent chaining.</returns>
    public static AssertingThat<ProcessMonitoring> HasReadAGrowingCpuTime(
        this AssertingThat<ProcessMonitoring> assertingThat,
        TimeSpan minimumGrowth)
    {
        var reads = assertingThat.InstanceToAssert.CpuTimes;
        Assert.True(reads.Count >= 2, $"Expected two CPU time reads, but found {reads.Count}");
        var before = Assert.IsType<Result<TimeSpan, string>.Success>(reads[^2]).Value;
        var after = Assert.IsType<Result<TimeSpan, string>.Success>(reads[^1]).Value;
        Assert.True(after - before >= minimumGrowth, $"Expected the CPU time to grow by {minimumGrowth}, but it grew by {after - before}");
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the samples of the last stop average <paramref name="expectedPercent"/> CPU, give or take
    /// <paramref name="tolerance"/> percentage points.
    /// </summary>
    /// <returns>The asserting instance for fluent chaining.</returns>
    public static AssertingThat<ProcessMonitoring> HasSampledAnAverageCpuOf(
        this AssertingThat<ProcessMonitoring> assertingThat,
        double expectedPercent,
        double tolerance)
    {
        var samples = assertingThat.InstanceToAssert.Samples;
        Assert.NotEmpty(samples);
        var average = samples.Average(sample => sample.CpuPercent.Value);
        Assert.InRange(average, expectedPercent - tolerance, expectedPercent + tolerance);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that between the last two CPU time reads the CPU time grew <paramref name="expectedRatio"/> times as fast
    /// as <paramref name="wallTime"/>, the time that passed between them, give or take <paramref name="tolerance"/>.
    /// </summary>
    /// <returns>The asserting instance for fluent chaining.</returns>
    public static AssertingThat<ProcessMonitoring> HasReadACpuTimeGrowingAt(
        this AssertingThat<ProcessMonitoring> assertingThat,
        double expectedRatio,
        TimeSpan wallTime,
        double tolerance)
    {
        var reads = assertingThat.InstanceToAssert.CpuTimes;
        Assert.True(reads.Count >= 2, $"Expected two CPU time reads, but found {reads.Count}");
        var before = Assert.IsType<Result<TimeSpan, string>.Success>(reads[^2]).Value;
        var after = Assert.IsType<Result<TimeSpan, string>.Success>(reads[^1]).Value;
        var ratio = (after - before) / wallTime;
        Assert.InRange(ratio, expectedRatio - tolerance, expectedRatio + tolerance);
        return assertingThat;
    }

    /// <summary>Asserts that the last CPU time read is a failure that names <paramref name="processId"/>.</summary>
    /// <returns>The asserting instance for fluent chaining.</returns>
    public static AssertingThat<ProcessMonitoring> HasFailedToReadTheCpuTimeOf(
        this AssertingThat<ProcessMonitoring> assertingThat,
        ProcessId processId)
    {
        var failure = Assert.IsType<Result<TimeSpan, string>.Failure>(assertingThat.InstanceToAssert.CpuTimes[^1]);
        var pid = processId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Assert.Contains(pid, failure.Error, StringComparison.Ordinal);
        return assertingThat;
    }
}
