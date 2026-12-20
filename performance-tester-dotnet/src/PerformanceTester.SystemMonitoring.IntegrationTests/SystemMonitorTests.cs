using JoanComasFdz.AssertingThat;
using PerformanceTester.IntegrationTesting.Progress;
using PerformanceTester.SystemMonitoring.IntegrationTests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.SystemMonitoring.IntegrationTests;

/// <summary>
/// Integration tests for <see cref="SystemMonitor"/>, reading the real system (<c>/proc</c> here).
/// </summary>
public sealed class SystemMonitorTests(ITestOutputHelper output) : IntegrationTest(output)
{
    /// <summary>Monitors until <paramref name="samples"/> samples are collected, however long that takes.</summary>
    private async Task MonitorUntilAsync(TimeSpan samplingInterval, int samples, ProgressRecorder<SystemMonitorProgress>? progress = null)
    {
        var recorder = progress ?? new ProgressRecorder<SystemMonitorProgress>();
        System.CreateSystemMonitoring(samplingInterval);
        await System.SystemMonitoring.StartAsync();
        await Asserting.That(System.SystemMonitoring.Monitor).StartsMonitoring(recorder.Report);
        await recorder.WaitUntilAsync(received => SystemMonitorProgressQueries.HasCollected(received, samples));
        await System.SystemMonitoring.StopAsync();
    }

    [Fact]
    public async Task GetMetrics_WhenMonitoring_ShouldCollectMetrics()
    {
        await MonitorUntilAsync(TimeSpan.FromMilliseconds(100), samples: 3);
        Asserting.That(System.SystemMonitoring.Monitor).HasCollectedMetrics();
    }

    [Fact]
    public async Task GetMetrics_WithFastSampling_ShouldCollectMultipleSamples()
    {
        await MonitorUntilAsync(TimeSpan.FromMilliseconds(50), samples: 5);
        Asserting.That(System.SystemMonitoring.Monitor).HasAtLeastMetrics(5);
    }

    [Fact]
    public async Task GetMetrics_WhenMonitoring_ShouldHaveValidMetrics()
    {
        await MonitorUntilAsync(TimeSpan.FromMilliseconds(100), samples: 3);
        Asserting.That(System.SystemMonitoring.Monitor).HasValidMetrics();
    }

    [Fact]
    public async Task GetMetrics_WhenMonitoring_ShouldHaveChronologicalTimestamps()
    {
        await MonitorUntilAsync(TimeSpan.FromMilliseconds(100), samples: 3);
        Asserting.That(System.SystemMonitoring.Monitor).HasChronologicalTimestamps();
    }

    [Fact]
    public async Task GetMetrics_WhenMonitoring_ShouldHavePlausibleMemory()
    {
        await MonitorUntilAsync(TimeSpan.FromMilliseconds(100), samples: 2);
        Asserting.That(System.SystemMonitoring.Monitor).HasPlausibleMemory();
    }

    [Fact]
    public async Task StartMonitoringAsync_ShouldReportTheLifecycleInOrder()
    {
        var progress = new ProgressRecorder<SystemMonitorProgress>();
        await MonitorUntilAsync(TimeSpan.FromMilliseconds(100), samples: 3, progress);
        await progress.WaitUntilAsync(SystemMonitorProgressQueries.HasStopped, TimeSpan.FromSeconds(10));
        Asserting.That(progress).ReportedTheLifecycleInOrder();
    }

    [Fact]
    public async Task StartMonitoringAsync_WhenCalledTwice_ShouldIgnoreTheSecondCall()
    {
        System.CreateSystemMonitoring(TimeSpan.FromMilliseconds(100));
        await System.SystemMonitoring.StartAsync();
        await Asserting.That(System.SystemMonitoring.Monitor).StartsMonitoring(_ => { });
        await Asserting.That(System.SystemMonitoring.Monitor).StartsMonitoring(_ => { });
        await System.SystemMonitoring.StopAsync();
        Asserting.That(System.SystemMonitoring.Monitor).HasCollectedMetrics();
    }

    [Fact]
    public async Task CpuCount_ShouldBeTheProcessorCount()
    {
        System.CreateSystemMonitoring();
        await System.SystemMonitoring.StartAsync();
        Asserting.That(System.SystemMonitoring.Monitor).HasValidCpuCount();
        await System.SystemMonitoring.StopAsync();
    }

    [Fact]
    public async Task GetMetrics_BeforeStartMonitoringAsync_ShouldBeEmpty()
    {
        System.CreateSystemMonitoring();
        await System.SystemMonitoring.StartAsync();
        await System.SystemMonitoring.StopAsync();
        Asserting.That(System.SystemMonitoring.Monitor).HasNoMetrics();
    }
}
