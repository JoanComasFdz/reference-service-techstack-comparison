using System.Diagnostics;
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
    public async Task StopAsync_WhenRecordingCurrentProcess_ShouldReturnMetrics()
    {
        // Arrange - Monitor current test process
        var currentProcessId = ProcessId.Parse(Environment.ProcessId).OrThrow();
        var samplingInterval = TimeSpan.FromMilliseconds(100);
        System.CreateProcessMonitoring(samplingInterval);
        var progress = new ProgressRecorder<ProcessMonitorProgress>();

        // Act - StartAsync returns after the first sample
        await System.ProcessMonitoring.StartAsync(currentProcessId, progress.Report);
        await System.ProcessMonitoring.StopAsync();

        // Assert
        Asserting.That(System.ProcessMonitoring).HasCollectedMetrics();
        Asserting.That(progress).HasReportedFirstSample();
    }

    [Fact]
    public async Task StopAsync_WithFastSampling_ShouldReturnMultipleSamples()
    {
        // Arrange - Fast sampling to collect many samples quickly
        var currentProcessId = ProcessId.Parse(Environment.ProcessId).OrThrow();
        var samplingInterval = TimeSpan.FromMilliseconds(50);
        System.CreateProcessMonitoring(samplingInterval);
        var progress = new ProgressRecorder<ProcessMonitorProgress>();
        await System.ProcessMonitoring.StartAsync(currentProcessId, progress.Report);

        // Act - Wait for exactly 5 samples (deterministic, no timing assumption)
        await progress.WaitUntilAsync(received => ProcessMonitorProgressQueries.CountSamples(received) >= 5);
        await System.ProcessMonitoring.StopAsync();

        // Assert - Verify we have at least 5 samples
        Asserting.That(System.ProcessMonitoring).HasAtLeastMetrics(5);
        Asserting.That(progress).HasReportedAtLeastSamples(5);
    }

    [Fact]
    public async Task StopAsync_WhenRecording_ShouldReturnValidMetrics()
    {
        // Arrange
        var currentProcessId = ProcessId.Parse(Environment.ProcessId).OrThrow();
        var samplingInterval = TimeSpan.FromMilliseconds(100);
        System.CreateProcessMonitoring(samplingInterval);
        var progress = new ProgressRecorder<ProcessMonitorProgress>();
        await System.ProcessMonitoring.StartAsync(currentProcessId, progress.Report);

        // Act - Generate some CPU load
        for (int i = 0; i < 1000000; i++)
        {
            _ = Math.Sqrt(i);
        }

        // Wait for more samples after load (to capture CPU metrics during load)
        await progress.WaitUntilAsync(received => ProcessMonitorProgressQueries.CountSamples(received) >= 3);
        await System.ProcessMonitoring.StopAsync();

        // Assert
        Asserting.That(System.ProcessMonitoring).HasValidMetrics(currentProcessId);
    }

    [Fact]
    public async Task StopAsync_WhenRecording_ShouldReturnChronologicalTimestamps()
    {
        // Arrange
        var currentProcessId = ProcessId.Parse(Environment.ProcessId).OrThrow();
        var samplingInterval = TimeSpan.FromMilliseconds(100);
        System.CreateProcessMonitoring(samplingInterval);
        var progress = new ProgressRecorder<ProcessMonitorProgress>();
        await System.ProcessMonitoring.StartAsync(currentProcessId, progress.Report);

        // Act - Wait for at least 3 samples to verify chronological order
        await progress.WaitUntilAsync(received => ProcessMonitorProgressQueries.CountSamples(received) >= 3);
        await System.ProcessMonitoring.StopAsync();

        // Assert
        Asserting.That(System.ProcessMonitoring).HasChronologicalTimestamps();
    }

    [Fact]
    public async Task StopAsync_WhenCalledTwice_ShouldReturnTheSameSamples()
    {
        // Arrange
        var currentProcessId = ProcessId.Parse(Environment.ProcessId).OrThrow();
        var samplingInterval = TimeSpan.FromMilliseconds(50);
        System.CreateProcessMonitoring(samplingInterval);
        var progress = new ProgressRecorder<ProcessMonitorProgress>();
        await System.ProcessMonitoring.StartAsync(currentProcessId, progress.Report);
        await progress.WaitUntilAsync(received => ProcessMonitorProgressQueries.CountSamples(received) >= 2);

        // Act
        await System.ProcessMonitoring.StopAsync();
        await System.ProcessMonitoring.StopAsync();

        // Assert
        Asserting.That(System.ProcessMonitoring).HasStoppedTwiceWithTheSameSamples();
    }

    [Fact]
    public async Task StartAsync_WhenCalledAgainAfterAStop_ShouldStartANewRecording()
    {
        // Arrange - a first recording, stopped
        var currentProcessId = ProcessId.Parse(Environment.ProcessId).OrThrow();
        var samplingInterval = TimeSpan.FromMilliseconds(100);
        System.CreateProcessMonitoring(samplingInterval);
        var progress = new ProgressRecorder<ProcessMonitorProgress>();
        await System.ProcessMonitoring.StartAsync(currentProcessId, progress.Report);
        await System.ProcessMonitoring.StopAsync();

        // Act
        await System.ProcessMonitoring.StartAsync(currentProcessId, progress.Report);
        await System.ProcessMonitoring.StopAsync();

        // Assert
        Asserting.That(System.ProcessMonitoring).HasRecordedTwiceApart();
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
    public async Task StartAsync_WhenTheProcessDoesNotExist_ShouldFail()
    {
        // Arrange - No process has this ID: Linux caps PIDs far below int.MaxValue, Windows uses multiples of 4.
        var missingProcessId = ProcessId.Parse(int.MaxValue).OrThrow();
        var samplingInterval = TimeSpan.FromMilliseconds(100);
        System.CreateProcessMonitoring(samplingInterval);
        var progress = new ProgressRecorder<ProcessMonitorProgress>();

        // Act
        await System.ProcessMonitoring.StartAsync(missingProcessId, progress.Report);

        // Assert
        Asserting.That(System.ProcessMonitoring).HasFailedToStartFor(missingProcessId);
        Asserting.That(progress).HasReportedProcessNotFound();
    }

    [Fact]
    public async Task StartAsync_WhenCancelled_ShouldThrowAndStopTheRecording()
    {
        // Arrange
        var currentProcessId = ProcessId.Parse(Environment.ProcessId).OrThrow();
        var samplingInterval = TimeSpan.FromMilliseconds(100);
        System.CreateProcessMonitoring(samplingInterval);
        var progress = new ProgressRecorder<ProcessMonitorProgress>();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        // Act
        var start = System.ProcessMonitoring.StartAsync(currentProcessId, progress.Report, cancellation.Token);

        // Assert - the loop the start began has ended
        await Asserting.That(start).IsCancelledAsync();
        await progress.WaitUntilAsync(ProcessMonitorProgressQueries.HasStopped);
    }

    [Fact]
    public void ReadCpuTime_AroundWork_ShouldGrowByAtLeastTheCpuTheWorkUsed()
    {
        // Arrange
        var currentProcessId = ProcessId.Parse(Environment.ProcessId).OrThrow();
        System.CreateProcessMonitoring();
        System.ProcessMonitoring.ReadCpuTime(currentProcessId);

        // Act - stay busy until the process has used 100 ms of CPU, checked independently of the monitor.
        // A fixed stretch of wall time isn't enough: a shared CI runner can give the thread less than half of it.
        using var self = Process.GetCurrentProcess();
        var cpuAtStart = self.TotalProcessorTime;
        var busy = Stopwatch.StartNew();
        var sum = 0.0;
        while (self.TotalProcessorTime - cpuAtStart < TimeSpan.FromMilliseconds(100) && busy.Elapsed < TimeSpan.FromSeconds(30))
        {
            for (var i = 0; i < 10_000; i++)
            {
                sum += Math.Sqrt(busy.ElapsedTicks);
            }

            self.Refresh();
        }

        System.ProcessMonitoring.ReadCpuTime(currentProcessId);

        // Assert - keep the busy loop's result, so the compiler can't drop the loop
        GC.KeepAlive(sum);
        Asserting.That(System.ProcessMonitoring).HasReadAGrowingCpuTime(TimeSpan.FromMilliseconds(100));
    }

    [Fact]
    public void ReadCpuTime_WhenTheProcessDoesNotExist_ShouldFailNamingIt()
    {
        // Arrange - No process has this ID: Linux caps PIDs far below int.MaxValue, Windows uses multiples of 4.
        var missingProcessId = ProcessId.Parse(int.MaxValue).OrThrow();
        System.CreateProcessMonitoring();

        // Act
        System.ProcessMonitoring.ReadCpuTime(missingProcessId);

        // Assert
        Asserting.That(System.ProcessMonitoring).HasFailedToReadTheCpuTimeOf(missingProcessId);
    }

    // A known load only while nothing else competes for the cores: CI runs these alone (Category=KnownLoad).
    [Fact]
    [Trait("Category", "KnownLoad")]
    public async Task StopAsync_WhenTheProcessKeepsOneCoreBusy_ShouldSampleAbout100Percent()
    {
        // Arrange - a known load: one core, all the time. 100 % is one full core, whatever the machine has.
        using var busy = OneBusyCore.Start();
        var samplingInterval = TimeSpan.FromMilliseconds(100);
        System.CreateProcessMonitoring(samplingInterval);
        var progress = new ProgressRecorder<ProcessMonitorProgress>();
        await System.ProcessMonitoring.StartAsync(busy.ProcessId, progress.Report);

        // Act - about 2 s of samples
        await progress.WaitUntilAsync(received => ProcessMonitorProgressQueries.CountSamples(received) >= 20, TimeSpan.FromSeconds(10));
        await System.ProcessMonitoring.StopAsync();

        // Assert
        Asserting.That(System.ProcessMonitoring).HasSampledAnAverageCpuOf(expectedPercent: 100, tolerance: 10);
    }

    // A known load only while nothing else competes for the cores: CI runs these alone (Category=KnownLoad).
    [Fact]
    [Trait("Category", "KnownLoad")]
    public async Task ReadCpuTime_WhenTheProcessKeepsOneCoreBusy_ShouldGrowAsFastAsTheClock()
    {
        // Arrange - a known load: one core, all the time
        using var busy = OneBusyCore.Start();
        System.CreateProcessMonitoring();
        System.ProcessMonitoring.ReadCpuTime(busy.ProcessId);
        var clock = Stopwatch.StartNew();

        // Act
        await Task.Delay(TimeSpan.FromSeconds(2));
        System.ProcessMonitoring.ReadCpuTime(busy.ProcessId);
        var wallTime = clock.Elapsed;

        // Assert - one CPU second per second, give or take 10 %
        Asserting.That(System.ProcessMonitoring).HasReadACpuTimeGrowingAt(expectedRatio: 1, wallTime, tolerance: 0.1);
    }
}
