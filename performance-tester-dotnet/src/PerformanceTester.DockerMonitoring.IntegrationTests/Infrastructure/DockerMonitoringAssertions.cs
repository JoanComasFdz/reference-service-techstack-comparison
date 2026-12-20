using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using Xunit;

namespace PerformanceTester.DockerMonitoring.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions on the metrics a <see cref="DockerMonitor"/> collected.
/// </summary>
public static class DockerMonitoringAssertions
{
    public static AssertingThat<DockerMonitor> HasCollectedMetricsFor(
        this AssertingThat<DockerMonitor> assertingThat,
        NonEmptyString containerName)
    {
        var metrics = assertingThat.InstanceToAssert.GetMetrics(containerName);
        Assert.NotEmpty(metrics);

        return assertingThat;
    }

    /// <summary>Asserts that <paramref name="started"/>, what <see cref="DockerMonitor.StartMonitoringAsync"/> returned, is a success.</summary>
    public static AssertingThat<DockerMonitor> HasStarted(
        this AssertingThat<DockerMonitor> assertingThat,
        Result<Unit, string> started)
    {
        Assert.IsType<Result<Unit, string>.Success>(started);

        return assertingThat;
    }

    /// <summary>
    /// Asserts that <paramref name="started"/>, what <see cref="DockerMonitor.StartMonitoringAsync"/> returned, is a
    /// failure that names <paramref name="containerName"/>.
    /// </summary>
    public static AssertingThat<DockerMonitor> HasFailedToStartFor(
        this AssertingThat<DockerMonitor> assertingThat,
        Result<Unit, string> started,
        NonEmptyString containerName)
    {
        var failure = Assert.IsType<Result<Unit, string>.Failure>(started);
        Assert.Contains(containerName.Value, failure.Error, StringComparison.Ordinal);

        return assertingThat;
    }

    public static AssertingThat<DockerMonitor> HasNotCollectedMetricsFor(
        this AssertingThat<DockerMonitor> assertingThat,
        NonEmptyString containerName)
    {
        var metrics = assertingThat.InstanceToAssert.GetMetrics(containerName);
        Assert.Empty(metrics);

        return assertingThat;
    }

    public static AssertingThat<DockerMonitor> HasMinimumSampleCountFor(
        this AssertingThat<DockerMonitor> assertingThat,
        NonEmptyString containerName,
        int expectedMinimum)
    {
        var metrics = assertingThat.InstanceToAssert.GetMetrics(containerName);
        Assert.True(metrics.Count >= expectedMinimum, $"{containerName} expected >= {expectedMinimum} samples, got {metrics.Count}");

        return assertingThat;
    }

    /// <summary>
    /// Asserts that every CPU percentage is within a reasonable bound. Not negative is guaranteed by the type.
    /// </summary>
    public static AssertingThat<DockerMonitor> HasValidCpuPercentagesFor(
        this AssertingThat<DockerMonitor> assertingThat,
        NonEmptyString containerName)
    {
        var metrics = assertingThat.InstanceToAssert.GetMetrics(containerName);
        foreach (var metric in metrics)
        {
            Assert.True(metric.CpuPercent <= 1000, $"{containerName} CPU% exceeds reasonable bound, got {metric.CpuPercent}");
        }

        return assertingThat;
    }

    public static AssertingThat<DockerMonitor> HasValidMemoryMeasurementsFor(
        this AssertingThat<DockerMonitor> assertingThat,
        NonEmptyString containerName)
    {
        var metrics = assertingThat.InstanceToAssert.GetMetrics(containerName);
        foreach (var metric in metrics)
        {
            Assert.True(metric.MemoryMB > 0, $"{containerName} Memory must be > 0 MB, got {metric.MemoryMB}");
            Assert.True(metric.MemoryMB <= 100_000, $"{containerName} Memory exceeds reasonable bound, got {metric.MemoryMB} MB");
        }

        return assertingThat;
    }

    public static AssertingThat<DockerMonitor> HasMetricsInChronologicalOrderFor(
        this AssertingThat<DockerMonitor> assertingThat,
        NonEmptyString containerName)
    {
        var metrics = assertingThat.InstanceToAssert.GetMetrics(containerName);
        var timestamps = metrics.Select(m => m.Timestamp).ToList();
        var ordered = timestamps.OrderBy(t => t).ToList();
        Assert.Equal(ordered, timestamps);

        return assertingThat;
    }

    /// <summary>
    /// Asserts that every metric of <paramref name="containerName"/> is timestamped in UTC, between
    /// <paramref name="from"/> and <paramref name="to"/>.
    /// </summary>
    public static AssertingThat<DockerMonitor> HasMetricsTimestampedInUtcBetween(
        this AssertingThat<DockerMonitor> assertingThat,
        NonEmptyString containerName,
        DateTime from,
        DateTime to)
    {
        var metrics = assertingThat.InstanceToAssert.GetMetrics(containerName);
        Assert.NotEmpty(metrics);
        Assert.All(metrics, m =>
        {
            Assert.Equal(DateTimeKind.Utc, m.Timestamp.Kind);
            Assert.InRange(m.Timestamp, from, to);
        });

        return assertingThat;
    }
}
