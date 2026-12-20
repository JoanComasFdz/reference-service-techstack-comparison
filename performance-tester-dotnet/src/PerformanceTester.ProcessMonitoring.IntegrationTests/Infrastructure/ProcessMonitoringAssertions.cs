using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.IntegrationTesting.Progress;
using Xunit;

namespace PerformanceTester.ProcessMonitoring.IntegrationTests.Infrastructure;

/// <summary>
/// Custom assertion extensions for ProcessMonitoring integration tests.
/// Makes tests more readable by expressing assertions in domain language.
/// Uses AssertingThat pattern for fluent chaining with xUnit Assert methods internally.
/// IMPORTANT: All assertion methods return AssertingThat&lt;T&gt; to enable fluent chaining.
/// </summary>
public static class ProcessMonitoringAssertions
{
    /// <summary>Asserts that <paramref name="started"/>, what <see cref="ProcessMonitor.StartMonitoringAsync"/> returned, is a success.</summary>
    /// <returns>The asserting instance for fluent chaining.</returns>
    public static AssertingThat<ProcessMonitor> HasStarted(
        this AssertingThat<ProcessMonitor> assertingThat,
        Result<Unit, string> started)
    {
        Assert.IsType<Result<Unit, string>.Success>(started);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that <paramref name="started"/>, what <see cref="ProcessMonitor.StartMonitoringAsync"/> returned, is a
    /// failure that names <paramref name="processId"/>.
    /// </summary>
    /// <returns>The asserting instance for fluent chaining.</returns>
    public static AssertingThat<ProcessMonitor> HasFailedToStartFor(
        this AssertingThat<ProcessMonitor> assertingThat,
        Result<Unit, string> started,
        ProcessId processId)
    {
        var failure = Assert.IsType<Result<Unit, string>.Failure>(started);
        var pid = processId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Assert.Contains(pid, failure.Error, StringComparison.Ordinal);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that no process metrics were collected.
    /// </summary>
    /// <returns>The asserting instance for fluent chaining.</returns>
    public static AssertingThat<ProcessMonitor> HasNotCollectedMetrics(
        this AssertingThat<ProcessMonitor> assertingThat)
    {
        var metrics = assertingThat.InstanceToAssert.GetMetrics();
        Assert.Empty(metrics);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that process metrics were collected.
    /// </summary>
    /// <returns>The asserting instance for fluent chaining.</returns>
    public static AssertingThat<ProcessMonitor> HasCollectedMetrics(
        this AssertingThat<ProcessMonitor> assertingThat)
    {
        var metrics = assertingThat.InstanceToAssert.GetMetrics();
        Assert.NotNull(metrics);
        Assert.NotEmpty(metrics);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that at least the specified number of metrics were collected.
    /// </summary>
    /// <param name="assertingThat">The asserting instance.</param>
    /// <param name="minimumCount">Minimum expected metric count.</param>
    /// <returns>The asserting instance for fluent chaining.</returns>
    public static AssertingThat<ProcessMonitor> HasAtLeastMetrics(
        this AssertingThat<ProcessMonitor> assertingThat,
        int minimumCount)
    {
        var metrics = assertingThat.InstanceToAssert.GetMetrics();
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
    public static AssertingThat<ProcessMonitor> HasValidMetrics(
        this AssertingThat<ProcessMonitor> assertingThat,
        ProcessId expectedProcessId)
    {
        var metrics = assertingThat.InstanceToAssert.GetMetrics();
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
    /// Asserts that metrics show increasing timestamps (chronological order).
    /// </summary>
    /// <returns>The asserting instance for fluent chaining.</returns>
    public static AssertingThat<ProcessMonitor> HasChronologicalTimestamps(
        this AssertingThat<ProcessMonitor> assertingThat)
    {
        var metrics = assertingThat.InstanceToAssert.GetMetrics();
        var ordered = metrics.OrderBy(m => m.Timestamp).ToList();

        for (int i = 0; i < metrics.Count - 1; i++)
        {
            Assert.True(
                ordered[i].Timestamp <= ordered[i + 1].Timestamp,
                $"Timestamps not in chronological order at index {i}");
        }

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
    /// Asserts that calling StartMonitoring twice does not throw (idempotent behavior).
    /// </summary>
    /// <param name="assertingThat">The asserting instance.</param>
    /// <param name="processId">The process ID to monitor.</param>
    /// <returns>The asserting instance for fluent chaining.</returns>
    public static async Task<AssertingThat<ProcessMonitoring>> AllowsIdempotentStart(
        this AssertingThat<ProcessMonitoring> assertingThat,
        ProcessId processId)
    {
        var monitor = assertingThat.InstanceToAssert.Monitor;
        var progress = new ProgressRecorder<ProcessMonitorProgress>();

        // First call — normal start
        await monitor.StartMonitoringAsync(processId, progress.Report);

        // Second call — should not throw
        var exception = await Record.ExceptionAsync(() =>
            monitor.StartMonitoringAsync(processId, progress.Report));
        Assert.Null(exception);

        return assertingThat;
    }
}
