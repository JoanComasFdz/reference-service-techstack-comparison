using JoanComasFdz.AssertingThat;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Recordings;
using PerformanceTester.Infrastructure.ValueObjects;
using Xunit;

namespace PerformanceTester.DockerMonitoring.IntegrationTests.Infrastructure;

/// <summary>
/// Assertions on what a <see cref="DockerMonitor"/> recording returned: its start, and its samples once stopped.
/// </summary>
public static class DockerMonitoringAssertions
{
    public static AssertingThat<DockerMonitoringSystem> HasCollectedMetricsFor(
        this AssertingThat<DockerMonitoringSystem> assertingThat,
        ContainerName containerName)
    {
        var metrics = assertingThat.InstanceToAssert.ReadSamples(containerName);
        Assert.NotEmpty(metrics);

        return assertingThat;
    }

    /// <summary>Asserts that the start, what <see cref="DockerMonitor.StartAsync"/> returned, is a success.</summary>
    public static AssertingThat<DockerMonitoringSystem> HasStarted(
        this AssertingThat<DockerMonitoringSystem> assertingThat)
    {
        Assert.IsType<Result<Recording<IReadOnlyList<DockerMetrics>>, string>.Success>(assertingThat.InstanceToAssert.Started);

        return assertingThat;
    }

    /// <summary>
    /// Asserts that the start, what <see cref="DockerMonitor.StartAsync"/> returned, is a failure that names
    /// <paramref name="containerName"/>.
    /// </summary>
    public static AssertingThat<DockerMonitoringSystem> HasFailedToStartFor(
        this AssertingThat<DockerMonitoringSystem> assertingThat,
        ContainerName containerName)
    {
        var failure = Assert.IsType<Result<Recording<IReadOnlyList<DockerMetrics>>, string>.Failure>(assertingThat.InstanceToAssert.Started);
        Assert.Contains(containerName.Value, failure.Error, StringComparison.Ordinal);

        return assertingThat;
    }

    public static AssertingThat<DockerMonitoringSystem> HasNotCollectedMetricsFor(
        this AssertingThat<DockerMonitoringSystem> assertingThat,
        ContainerName containerName)
    {
        var metrics = assertingThat.InstanceToAssert.ReadSamples(containerName);
        Assert.Empty(metrics);

        return assertingThat;
    }

    public static AssertingThat<DockerMonitoringSystem> HasMinimumSampleCountFor(
        this AssertingThat<DockerMonitoringSystem> assertingThat,
        ContainerName containerName,
        int expectedMinimum)
    {
        var metrics = assertingThat.InstanceToAssert.ReadSamples(containerName);
        Assert.True(metrics.Count >= expectedMinimum, $"{containerName} expected >= {expectedMinimum} samples, got {metrics.Count}");

        return assertingThat;
    }

    /// <summary>
    /// Asserts that every CPU percentage is within a reasonable bound. Not negative is guaranteed by the type.
    /// </summary>
    public static AssertingThat<DockerMonitoringSystem> HasValidCpuPercentagesFor(
        this AssertingThat<DockerMonitoringSystem> assertingThat,
        ContainerName containerName)
    {
        var metrics = assertingThat.InstanceToAssert.ReadSamples(containerName);
        foreach (var metric in metrics)
        {
            Assert.True(metric.CpuPercent <= 1000, $"{containerName} CPU% exceeds reasonable bound, got {metric.CpuPercent}");
        }

        return assertingThat;
    }

    public static AssertingThat<DockerMonitoringSystem> HasValidMemoryMeasurementsFor(
        this AssertingThat<DockerMonitoringSystem> assertingThat,
        ContainerName containerName)
    {
        var metrics = assertingThat.InstanceToAssert.ReadSamples(containerName);
        foreach (var metric in metrics)
        {
            Assert.True(metric.MemoryMB > 0, $"{containerName} Memory must be > 0 MB, got {metric.MemoryMB}");
            Assert.True(metric.MemoryMB <= 100_000, $"{containerName} Memory exceeds reasonable bound, got {metric.MemoryMB} MB");
        }

        return assertingThat;
    }

    public static AssertingThat<DockerMonitoringSystem> HasMetricsInChronologicalOrderFor(
        this AssertingThat<DockerMonitoringSystem> assertingThat,
        ContainerName containerName)
    {
        var metrics = assertingThat.InstanceToAssert.ReadSamples(containerName);
        var timestamps = metrics.Select(m => m.Timestamp).ToList();
        var ordered = timestamps.OrderBy(t => t).ToList();
        Assert.Equal(ordered, timestamps);

        return assertingThat;
    }

    /// <summary>
    /// Asserts that every metric of <paramref name="containerName"/> is timestamped in UTC, between
    /// <paramref name="from"/> and <paramref name="to"/>.
    /// </summary>
    public static AssertingThat<DockerMonitoringSystem> HasMetricsTimestampedInUtcBetween(
        this AssertingThat<DockerMonitoringSystem> assertingThat,
        ContainerName containerName,
        DateTime from,
        DateTime to)
    {
        var metrics = assertingThat.InstanceToAssert.ReadSamples(containerName);
        Assert.NotEmpty(metrics);
        Assert.All(metrics, m =>
        {
            Assert.Equal(TimeSpan.Zero, m.Timestamp.Offset);
            Assert.InRange(m.Timestamp, from, to);
        });

        return assertingThat;
    }
}
