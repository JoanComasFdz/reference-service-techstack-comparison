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
    private async Task MonitorForAsync(TimeSpan samplingInterval, TimeSpan duration, Action<SystemMonitorProgress> reportProgress)
    {
        System.CreateSystemMonitoring(samplingInterval);
        await System.SystemMonitoring.StartAsync();
        await Asserting.That(System.SystemMonitoring.Monitor).StartsMonitoring(reportProgress);
        await Task.Delay(duration);
        await System.SystemMonitoring.StopAsync();
    }

    [Fact]
    public async Task GetMetrics_WhenMonitoring_ShouldCollectMetrics()
    {
        await MonitorForAsync(TimeSpan.FromMilliseconds(100), TimeSpan.FromSeconds(1), _ => { });
        Asserting.That(System.SystemMonitoring.Monitor).HasCollectedMetrics();
    }

    [Fact]
    public async Task GetMetrics_WithFastSampling_ShouldCollectMultipleSamples()
    {
        await MonitorForAsync(TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(500), _ => { });
        Asserting.That(System.SystemMonitoring.Monitor).HasAtLeastMetrics(5);
    }

    [Fact]
    public async Task GetMetrics_WhenMonitoring_ShouldHaveValidMetrics()
    {
        await MonitorForAsync(TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(500), _ => { });
        Asserting.That(System.SystemMonitoring.Monitor).HasValidMetrics();
    }

    [Fact]
    public async Task GetMetrics_WhenMonitoring_ShouldHaveChronologicalTimestamps()
    {
        await MonitorForAsync(TimeSpan.FromMilliseconds(100), TimeSpan.FromSeconds(1), _ => { });
        Asserting.That(System.SystemMonitoring.Monitor).HasChronologicalTimestamps();
    }

    [Fact]
    public async Task GetMetrics_WhenMonitoring_ShouldHavePlausibleMemory()
    {
        await MonitorForAsync(TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(300), _ => { });
        Asserting.That(System.SystemMonitoring.Monitor).HasPlausibleMemory();
    }

    [Fact]
    public async Task StartMonitoringAsync_ShouldReportTheLifecycleInOrder()
    {
        var progress = new ProgressRecorder<SystemMonitorProgress>();
        await MonitorForAsync(TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(500), progress.Report);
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
