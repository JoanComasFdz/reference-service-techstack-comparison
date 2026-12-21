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
        await Asserting.That(System.SystemMonitoring).StartsMonitoring(recorder.Report);
        await recorder.WaitUntilAsync(received => SystemMonitorProgressQueries.HasCollected(received, samples));
        await System.SystemMonitoring.StopAsync();
    }

    [Fact]
    public async Task StopAsync_WhenMonitoring_ShouldCollectMetrics()
    {
        await MonitorUntilAsync(TimeSpan.FromMilliseconds(100), samples: 3);
        Asserting.That(System.SystemMonitoring).HasCollectedMetrics();
    }

    [Fact]
    public async Task StopAsync_WithFastSampling_ShouldCollectMultipleSamples()
    {
        await MonitorUntilAsync(TimeSpan.FromMilliseconds(50), samples: 5);
        Asserting.That(System.SystemMonitoring).HasAtLeastMetrics(5);
    }

    [Fact]
    public async Task StopAsync_WhenMonitoring_ShouldHaveValidMetrics()
    {
        await MonitorUntilAsync(TimeSpan.FromMilliseconds(100), samples: 3);
        Asserting.That(System.SystemMonitoring).HasValidMetrics();
    }

    [Fact]
    public async Task StopAsync_WhenMonitoring_ShouldHaveChronologicalTimestamps()
    {
        await MonitorUntilAsync(TimeSpan.FromMilliseconds(100), samples: 3);
        Asserting.That(System.SystemMonitoring).HasChronologicalTimestamps();
    }

    [Fact]
    public async Task StopAsync_WhenMonitoring_ShouldHavePlausibleMemory()
    {
        await MonitorUntilAsync(TimeSpan.FromMilliseconds(100), samples: 2);
        Asserting.That(System.SystemMonitoring).HasPlausibleMemory();
    }

    [Fact]
    public async Task StartAsync_ShouldReportTheLifecycleInOrder()
    {
        var progress = new ProgressRecorder<SystemMonitorProgress>();
        await MonitorUntilAsync(TimeSpan.FromMilliseconds(100), samples: 3, progress);
        await progress.WaitUntilAsync(SystemMonitorProgressQueries.HasStopped, TimeSpan.FromSeconds(10));
        Asserting.That(progress).ReportedTheLifecycleInOrder();
    }

    [Fact]
    public async Task StartAsync_WhenCalledAgainAfterAStop_ShouldStartANewRecording()
    {
        await MonitorUntilAsync(TimeSpan.FromMilliseconds(100), samples: 2);
        var progress = new ProgressRecorder<SystemMonitorProgress>();
        await Asserting.That(System.SystemMonitoring).StartsMonitoring(progress.Report);
        await progress.WaitUntilAsync(received => SystemMonitorProgressQueries.HasCollected(received, 2));
        await System.SystemMonitoring.StopAsync();
        Asserting.That(System.SystemMonitoring).HasRecordedTwiceApart();
    }

    [Fact]
    public void CpuCount_ShouldBeTheProcessorCount()
    {
        System.CreateSystemMonitoring();
        Asserting.That(System.SystemMonitoring.Monitor).HasValidCpuCount();
    }
}
