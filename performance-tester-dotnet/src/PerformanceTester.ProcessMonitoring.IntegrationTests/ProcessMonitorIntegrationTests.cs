using JoanComasFdz.AssertingThat;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.IntegrationTesting.Progress;
using PerformanceTester.ProcessMonitoring.IntegrationTests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.ProcessMonitoring.IntegrationTests;

/// <summary>
/// Integration tests for ProcessMonitor functionality.
/// Tests the public <see cref="ProcessMonitor"/> API with real process monitoring.
/// Monitors the current test process (self-monitoring pattern).
/// </summary>
public sealed class ProcessMonitorIntegrationTests(ITestOutputHelper output) : IntegrationTest(output)
{
    [Fact]
    public async Task GetCollectedMetrics_WhenMonitoringCurrentProcess_ShouldCollectMetrics()
    {
        // Arrange - Monitor current test process
        var currentProcessId = ProcessId.Parse(Environment.ProcessId).OrThrow();
        var samplingInterval = TimeSpan.FromMilliseconds(100);
        System.CreateProcessMonitoring(samplingInterval);

        // Start BackgroundServices
        await System.ProcessMonitoring.StartAsync();

        // Collect progress for deterministic synchronization
        var progress = new ProgressRecorder<ProcessMonitorProgress>();

        // Start monitoring the current process (waits for first sample - returns after first sample collected)
        var started = await System.ProcessMonitoring.Monitor.StartMonitoringAsync(currentProcessId, progress.Report);

        // Stop BackgroundServices (allows metrics collection to complete)
        await System.ProcessMonitoring.StopAsync();

        // Assert
        Asserting.That(System.ProcessMonitoring.Monitor).HasStarted(started);
        Asserting.That(System.ProcessMonitoring.Monitor).HasCollectedMetrics();
        Asserting.That(progress).HasReportedFirstSample();
    }

    [Fact]
    public async Task GetCollectedMetrics_WithFastSampling_ShouldCollectMultipleSamples()
    {
        // Arrange - Fast sampling to collect many samples quickly
        var currentProcessId = ProcessId.Parse(Environment.ProcessId).OrThrow();
        var samplingInterval = TimeSpan.FromMilliseconds(50);
        System.CreateProcessMonitoring(samplingInterval);

        // Start BackgroundService
        await System.ProcessMonitoring.StartAsync();

        // Collect progress for deterministic synchronization
        var progress = new ProgressRecorder<ProcessMonitorProgress>();

        // Start monitoring the current process
        await System.ProcessMonitoring.Monitor.StartMonitoringAsync(currentProcessId, progress.Report);

        // Act - Wait for exactly 5 samples (deterministic, no timing assumption)
        await progress.WaitUntilAsync(received => ProcessMonitorProgressQueries.CountSamples(received) >= 5);

        // Stop monitoring
        await System.ProcessMonitoring.StopAsync();

        // Assert - Verify we have at least 5 samples
        Asserting.That(System.ProcessMonitoring.Monitor).HasAtLeastMetrics(5);
        Asserting.That(progress).HasReportedAtLeastSamples(5);
    }

    [Fact]
    public async Task GetCollectedMetrics_WhenMonitoring_ShouldHaveValidMetrics()
    {
        // Arrange
        var currentProcessId = ProcessId.Parse(Environment.ProcessId).OrThrow();
        var samplingInterval = TimeSpan.FromMilliseconds(100);
        System.CreateProcessMonitoring(samplingInterval);

        await System.ProcessMonitoring.StartAsync();

        // Collect progress for deterministic synchronization
        var progress = new ProgressRecorder<ProcessMonitorProgress>();

        // Start monitoring
        await System.ProcessMonitoring.Monitor.StartMonitoringAsync(currentProcessId, progress.Report);

        // Wait for first sample before generating load
        await progress.WaitUntilAsync(received => ProcessMonitorProgressQueries.CountSamples(received) >= 1);

        // Act - Generate some CPU load
        for (int i = 0; i < 1000000; i++)
        {
            _ = Math.Sqrt(i);
        }

        // Wait for more samples after load (to capture CPU metrics during load)
        await progress.WaitUntilAsync(received => ProcessMonitorProgressQueries.CountSamples(received) >= 3);

        await System.ProcessMonitoring.StopAsync();

        // Assert
        Asserting.That(System.ProcessMonitoring.Monitor).HasValidMetrics(currentProcessId);
    }

    [Fact]
    public async Task GetCollectedMetrics_WhenMonitoring_ShouldHaveChronologicalTimestamps()
    {
        // Arrange
        var currentProcessId = ProcessId.Parse(Environment.ProcessId).OrThrow();
        var samplingInterval = TimeSpan.FromMilliseconds(100);
        System.CreateProcessMonitoring(samplingInterval);

        await System.ProcessMonitoring.StartAsync();

        // Collect progress for deterministic synchronization
        var progress = new ProgressRecorder<ProcessMonitorProgress>();

        // Start monitoring
        await System.ProcessMonitoring.Monitor.StartMonitoringAsync(currentProcessId, progress.Report);

        // Act - Wait for at least 3 samples to verify chronological order
        await progress.WaitUntilAsync(received => ProcessMonitorProgressQueries.CountSamples(received) >= 3);

        await System.ProcessMonitoring.StopAsync();

        // Assert
        Asserting.That(System.ProcessMonitoring.Monitor).HasChronologicalTimestamps();
    }

    [Fact]
    public void AddProcessMonitoring_WithInvalidProcessId_ShouldReject()
    {
        // Act & Assert
        Asserting.That(System).RejectsInvalidProcessId(invalidProcessId: 0);
    }

    [Fact]
    public void AddProcessMonitoring_WithNegativeProcessId_ShouldReject()
    {
        // Act & Assert
        Asserting.That(System).RejectsInvalidProcessId(invalidProcessId: -1);
    }

    [Fact]
    public async Task StartMonitoring_WhenTheProcessDoesNotExist_ShouldFailAndCollectNothing()
    {
        // Arrange - No process has this ID: Linux caps PIDs far below int.MaxValue, Windows uses multiples of 4.
        var missingProcessId = ProcessId.Parse(int.MaxValue).OrThrow();
        var samplingInterval = TimeSpan.FromMilliseconds(100);
        System.CreateProcessMonitoring(samplingInterval);
        await System.ProcessMonitoring.StartAsync();
        var progress = new ProgressRecorder<ProcessMonitorProgress>();

        // Act
        var started = await System.ProcessMonitoring.Monitor.StartMonitoringAsync(missingProcessId, progress.Report);
        await System.ProcessMonitoring.StopAsync();

        // Assert
        Asserting.That(System.ProcessMonitoring.Monitor).HasFailedToStartFor(started, missingProcessId);
        Asserting.That(System.ProcessMonitoring.Monitor).HasNotCollectedMetrics();
    }

    [Fact]
    public async Task StartMonitoring_WhenCalledTwice_ShouldNotThrow()
    {
        // Arrange - Monitor current test process
        var currentProcessId = ProcessId.Parse(Environment.ProcessId).OrThrow();
        var samplingInterval = TimeSpan.FromMilliseconds(100);
        System.CreateProcessMonitoring(samplingInterval);
        await System.ProcessMonitoring.StartAsync();

        // Act & Assert — second call is idempotent
        await Asserting.That(System.ProcessMonitoring).AllowsIdempotentStart(currentProcessId);

        await System.ProcessMonitoring.StopAsync();
    }

    [Fact]
    public async Task StartMonitoring_AfterTheHostStopped_ShouldFailAtOnce()
    {
        // Arrange - the host starts and stops before monitoring is requested
        var currentProcessId = ProcessId.Parse(Environment.ProcessId).OrThrow();
        var samplingInterval = TimeSpan.FromMilliseconds(100);
        System.CreateProcessMonitoring(samplingInterval);
        await System.ProcessMonitoring.StartAsync();
        await System.ProcessMonitoring.StopAsync();
        var progress = new ProgressRecorder<ProcessMonitorProgress>();

        // Act - no cancellation token: before the fix this waited forever
        var timeout = TimeSpan.FromSeconds(5);
        var started = await System.ProcessMonitoring.Monitor.StartMonitoringAsync(currentProcessId, progress.Report).WaitAsync(timeout);

        // Assert
        Assert.IsType<Result<Unit, string>.Failure>(started);
        Asserting.That(System.ProcessMonitoring.Monitor).HasNotCollectedMetrics();
    }
}
