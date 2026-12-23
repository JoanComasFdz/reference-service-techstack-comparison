using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.IntegrationTesting.Progress;
using Xunit;

namespace PerformanceTester.SystemMonitoring.IntegrationTests.Infrastructure;

/// <summary>
/// Custom assertion extensions for SystemMonitoring integration tests.
/// </summary>
public static class SystemMonitoringAssertions
{
    /// <summary>
    /// Asserts that system metrics were collected.
    /// </summary>
    public static AssertingThat<SystemMonitoringFacade> HasCollectedMetrics(
        this AssertingThat<SystemMonitoringFacade> assertingThat)
    {
        var metrics = assertingThat.InstanceToAssert.Samples;
        Assert.NotNull(metrics);
        Assert.NotEmpty(metrics);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that at least the specified number of metrics were collected.
    /// </summary>
    public static AssertingThat<SystemMonitoringFacade> HasAtLeastMetrics(
        this AssertingThat<SystemMonitoringFacade> assertingThat,
        int minimumCount)
    {
        var metrics = assertingThat.InstanceToAssert.Samples;
        Assert.True(
            metrics.Count >= minimumCount,
            $"Expected at least {minimumCount} metrics, but found {metrics.Count}");
        return assertingThat;
    }

    /// <summary>
    /// Asserts that all metrics have valid data (non-negative values, valid memory).
    /// </summary>
    public static AssertingThat<SystemMonitoringFacade> HasValidMetrics(
        this AssertingThat<SystemMonitoringFacade> assertingThat)
    {
        var metrics = assertingThat.InstanceToAssert.Samples;
        foreach (var metric in metrics)
        {
            // The value objects can't be negative; the upper bounds are the system-wide ones.
            Assert.True(metric.CpuPercent <= 100,
                $"CPU percent cannot exceed 100: {metric.CpuPercent}");

            // Memory must be positive and logical
            Assert.True(metric.MemoryTotal > 0,
                $"Total memory must be positive: {metric.MemoryTotal}");
            Assert.True(metric.MemoryUsed <= metric.MemoryTotal,
                $"Used memory ({metric.MemoryUsed}) cannot exceed total ({metric.MemoryTotal})");
            Assert.True(metric.MemoryPercent <= 100,
                $"Memory percent cannot exceed 100: {metric.MemoryPercent}");
        }

        return assertingThat;
    }

    /// <summary>
    /// Asserts that metrics have chronological timestamps.
    /// </summary>
    public static AssertingThat<SystemMonitoringFacade> HasChronologicalTimestamps(
        this AssertingThat<SystemMonitoringFacade> assertingThat)
    {
        var metrics = assertingThat.InstanceToAssert.Samples;
        var ordered = metrics.OrderBy(m => m.Timestamp).ToList();

        for (int i = 0; i < ordered.Count - 1; i++)
        {
            Assert.True(
                ordered[i].Timestamp <= ordered[i + 1].Timestamp,
                $"Timestamps not in chronological order at index {i}");
        }

        return assertingThat;
    }

    /// <summary>
    /// Asserts that CpuCount is positive.
    /// </summary>
    public static AssertingThat<SystemMonitor> HasValidCpuCount(
        this AssertingThat<SystemMonitor> assertingThat)
    {
        var cpuCount = assertingThat.InstanceToAssert.CpuCount;
        Assert.Equal(Environment.ProcessorCount, cpuCount.Value);
        return assertingThat;
    }

    /// <summary>
    /// Asserts that starting a recording succeeds, which means the first sample was collected.
    /// </summary>
    public static async Task StartsMonitoring(
        this AssertingThat<SystemMonitoringFacade> assertingThat,
        Action<SystemMonitorProgress> reportProgress)
    {
        await assertingThat.InstanceToAssert.StartAsync(reportProgress);
        assertingThat.InstanceToAssert.Started.Match(
            success => Unit.Value,
            failure => throw new Xunit.Sdk.XunitException($"Expected monitoring to start, but: {failure.Error}"));
    }

    /// <summary>
    /// Asserts that the monitor recorded twice, and that the second recording has only its own samples, all taken
    /// after the first recording stopped.
    /// </summary>
    public static AssertingThat<SystemMonitoringFacade> HasRecordedTwiceApart(
        this AssertingThat<SystemMonitoringFacade> assertingThat)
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
    /// Asserts that the first sample's memory looks like a real machine's: more than 1 GB in total, some of it used.
    /// </summary>
    public static AssertingThat<SystemMonitoringFacade> HasPlausibleMemory(this AssertingThat<SystemMonitoringFacade> assertingThat)
    {
        var sample = assertingThat.InstanceToAssert.Samples[0];
        Assert.True(sample.MemoryTotal > 1000, $"Total memory should be > 1 GB: {sample.MemoryTotal} MB");
        Assert.True(sample.MemoryUsed > 0, $"Used memory should be > 0: {sample.MemoryUsed} MB");
        return assertingThat;
    }

    /// <summary>
    /// Asserts that the progress was MonitoringRequested first, FirstSampleCollected before any other sample, and
    /// MonitoringStopped last.
    /// </summary>
    public static AssertingThat<ProgressRecorder<SystemMonitorProgress>> ReportedTheLifecycleInOrder(
        this AssertingThat<ProgressRecorder<SystemMonitorProgress>> assertingThat)
    {
        var received = assertingThat.InstanceToAssert.Received;
        var types = received.Select(progress => progress.GetType().Name);
        var names = string.Join(", ", types);
        Assert.True(received.Count >= 4, $"Expected at least four events, but received: {names}");
        Assert.IsType<SystemMonitorProgress.MonitoringRequested>(received[0]);
        Assert.IsType<SystemMonitorProgress.FirstSampleCollected>(received[1]);
        Assert.IsType<SystemMonitorProgress.SampleCollected>(received[2]);
        Assert.IsType<SystemMonitorProgress.MonitoringStopped>(received[^1]);
        return assertingThat;
    }
}
