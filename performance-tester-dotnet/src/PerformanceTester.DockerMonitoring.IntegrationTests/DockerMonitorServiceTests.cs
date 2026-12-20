using JoanComasFdz.AssertingThat;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PerformanceTester.DockerMonitoring.IntegrationTests.Infrastructure;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.IntegrationTesting.Progress;
using Xunit.Abstractions;

namespace PerformanceTester.DockerMonitoring.IntegrationTests;

/// <summary>
/// Integration tests for <see cref="DockerMonitor"/> against the real test containers.
/// </summary>
public sealed class DockerMonitorServiceTests : IntegrationTest
{
    private static readonly PostgresContainerName PostgresName = DockerMonitoringSystem.PostgresName;
    private static readonly RabbitMqContainerName RabbitMqName = DockerMonitoringSystem.RabbitMqName;

    public DockerMonitorServiceTests(ITestOutputHelper output) : base(output)
    {
    }

    private static Task WaitForSamplesAsync(ProgressRecorder<DockerMonitorProgress> progress, int minimumCount) =>
        progress.WaitUntilAsync(received =>
            DockerMonitorProgressQueries.CountSamples(received, PostgresName) >= minimumCount
            && DockerMonitorProgressQueries.CountSamples(received, RabbitMqName) >= minimumCount);

    [Fact]
    public async Task StartMonitoringAsync_WhenCalled_ShouldCollectMetricsForBothContainers()
    {
        var progress = new ProgressRecorder<DockerMonitorProgress>();
        var started = await System.StartMonitoringAsync(progress.Report);

        await progress.WaitUntilAsync(received => DockerMonitorProgressQueries.HasReported<DockerMonitorProgress.Connected>(received, PostgresName));
        await WaitForSamplesAsync(progress, minimumCount: 1);
        await System.StopMonitoringAsync();

        Asserting.That(System.Monitor).HasStarted(started);
        Asserting.That(System.Monitor).HasCollectedMetricsFor(PostgresName);
        Asserting.That(System.Monitor).HasCollectedMetricsFor(RabbitMqName);
    }

    [Fact]
    public async Task StopMonitoringAsync_WhenCalled_ShouldKeepTheCollectedMetrics()
    {
        var progress = new ProgressRecorder<DockerMonitorProgress>();
        await System.StartMonitoringAsync(progress.Report);
        await WaitForSamplesAsync(progress, minimumCount: 1);

        await System.StopMonitoringAsync();
        Asserting.That(System.Monitor).HasCollectedMetricsFor(PostgresName);
        Asserting.That(System.Monitor).HasCollectedMetricsFor(RabbitMqName);
    }

    [Fact]
    public async Task DockerMonitor_ShouldCollectMetricsOnEachDockerPush()
    {
        var progress = new ProgressRecorder<DockerMonitorProgress>();
        await System.StartMonitoringAsync(progress.Report);

        await WaitForSamplesAsync(progress, minimumCount: 3);
        await System.StopMonitoringAsync();

        Asserting.That(System.Monitor).HasMinimumSampleCountFor(PostgresName, expectedMinimum: 3);
        Asserting.That(System.Monitor).HasMinimumSampleCountFor(RabbitMqName, expectedMinimum: 3);
    }

    [Fact]
    public async Task DockerMonitor_WhenContainerDoesNotExist_ShouldFailToStartAndCollectNothing()
    {
        var progress = new ProgressRecorder<DockerMonitorProgress>();
        var nonexistentRabbitMq = RabbitMqContainerName.Parse("nonexistent-container").OrThrow();
        var nonexistentPostgres = PostgresContainerName.Parse("nonexistent-container-pg").OrThrow();
        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddDockerMonitoring(nonexistentRabbitMq, nonexistentPostgres);
        using var host = builder.Build();
        var monitor = host.Services.GetRequiredService<DockerMonitor>();
        await host.StartAsync();

        var started = await monitor.StartMonitoringAsync(progress.Report);
        await progress.WaitUntilAsync(received => DockerMonitorProgressQueries.HasReported<DockerMonitorProgress.Failed>(received, nonexistentRabbitMq));
        await host.StopAsync();

        Asserting.That(progress).HasReported<DockerMonitorProgress.Failed>(nonexistentRabbitMq);
        Asserting.That(monitor).HasFailedToStartFor(started, nonexistentRabbitMq);
        Asserting.That(monitor).HasFailedToStartFor(started, nonexistentPostgres);
        Asserting.That(monitor).HasNotCollectedMetricsFor(nonexistentRabbitMq);
    }

    [Fact]
    public async Task DockerMonitor_ShouldCalculateCpuPercent_WithinReasonableBounds()
    {
        var progress = new ProgressRecorder<DockerMonitorProgress>();
        await System.StartMonitoringAsync(progress.Report);

        await WaitForSamplesAsync(progress, minimumCount: 1);
        await System.StopMonitoringAsync();

        Asserting.That(System.Monitor).HasValidCpuPercentagesFor(PostgresName);
        Asserting.That(System.Monitor).HasValidCpuPercentagesFor(RabbitMqName);
    }

    [Fact]
    public async Task DockerMonitor_ShouldCalculateMemoryMB_WithinReasonableBounds()
    {
        var progress = new ProgressRecorder<DockerMonitorProgress>();
        await System.StartMonitoringAsync(progress.Report);

        await WaitForSamplesAsync(progress, minimumCount: 1);
        await System.StopMonitoringAsync();

        Asserting.That(System.Monitor).HasValidMemoryMeasurementsFor(PostgresName);
        Asserting.That(System.Monitor).HasValidMemoryMeasurementsFor(RabbitMqName);
    }

    [Fact]
    public async Task GetMetrics_ShouldReturnChronologicalOrder()
    {
        var progress = new ProgressRecorder<DockerMonitorProgress>();
        await System.StartMonitoringAsync(progress.Report);

        await WaitForSamplesAsync(progress, minimumCount: 2);
        await System.StopMonitoringAsync();

        Asserting.That(System.Monitor).HasMetricsInChronologicalOrderFor(PostgresName);
        Asserting.That(System.Monitor).HasMetricsInChronologicalOrderFor(RabbitMqName);
    }

    [Fact]
    public async Task GetMetrics_ShouldBeTimestampedWithDockersReadTimeInUtc()
    {
        // Docker's clock and the tester's are the same host clock; a second of slack covers rounding.
        var from = DateTime.UtcNow.AddSeconds(-1);
        var progress = new ProgressRecorder<DockerMonitorProgress>();
        await System.StartMonitoringAsync(progress.Report);

        await WaitForSamplesAsync(progress, minimumCount: 2);
        await System.StopMonitoringAsync();
        var to = DateTime.UtcNow.AddSeconds(1);

        Asserting.That(System.Monitor).HasMetricsTimestampedInUtcBetween(PostgresName, from, to);
        Asserting.That(System.Monitor).HasMetricsTimestampedInUtcBetween(RabbitMqName, from, to);
    }

    [Fact]
    public async Task DockerMonitor_ShouldReportConnectingThenConnected()
    {
        var progress = new ProgressRecorder<DockerMonitorProgress>();
        var started = await System.StartMonitoringAsync(progress.Report);

        await progress.WaitUntilAsync(received => DockerMonitorProgressQueries.HasReported<DockerMonitorProgress.Connected>(received, PostgresName));
        await System.StopMonitoringAsync();

        Asserting.That(progress).HasReported<DockerMonitorProgress.Connecting>(PostgresName);
        Asserting.That(progress).HasReported<DockerMonitorProgress.Connected>(PostgresName);
    }

    [Fact]
    public async Task DockerMonitor_ShouldReportMonitoringCompletedOnNormalShutdown()
    {
        var progress = new ProgressRecorder<DockerMonitorProgress>();
        await System.StartMonitoringAsync(progress.Report);
        await WaitForSamplesAsync(progress, minimumCount: 2);

        await System.StopMonitoringAsync();
        Asserting.That(progress).HasReported<DockerMonitorProgress.MonitoringCompleted>(PostgresName);
        Asserting.That(progress).HasReported<DockerMonitorProgress.MonitoringCompleted>(RabbitMqName);
    }
}
