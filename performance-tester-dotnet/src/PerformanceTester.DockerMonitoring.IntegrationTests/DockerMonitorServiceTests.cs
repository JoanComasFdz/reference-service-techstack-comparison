using JoanComasFdz.AssertingThat;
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
    private static readonly ContainerName PostgresName = DockerMonitoringSystem.PostgresName.ToContainerName();
    private static readonly ContainerName RabbitMqName = DockerMonitoringSystem.RabbitMqName.ToContainerName();

    public DockerMonitorServiceTests(ITestOutputHelper output) : base(output)
    {
    }

    private static Task WaitForSamplesAsync(ProgressRecorder<DockerMonitorProgress> progress, int minimumCount) =>
        progress.WaitUntilAsync(received => HasSamplesOfBoth(received, minimumCount));

    private static bool HasSamplesOfBoth(IReadOnlyList<DockerMonitorProgress> received, int minimumCount)
    {
        var postgres = DockerMonitorProgressQueries.CountSamples(received, PostgresName);
        var rabbitMq = DockerMonitorProgressQueries.CountSamples(received, RabbitMqName);
        return postgres >= minimumCount && rabbitMq >= minimumCount;
    }

    [Fact]
    public async Task StartAsync_WhenCalled_ShouldCollectMetricsForBothContainers()
    {
        var progress = new ProgressRecorder<DockerMonitorProgress>();
        await System.StartMonitoringAsync(progress.Report);

        await progress.WaitUntilAsync(received => DockerMonitorProgressQueries.HasReported<DockerMonitorProgress.Connected>(received, PostgresName));
        await WaitForSamplesAsync(progress, minimumCount: 1);
        await System.StopMonitoringAsync();

        Asserting.That(System).HasStarted();
        Asserting.That(System).HasCollectedMetricsFor(PostgresName);
        Asserting.That(System).HasCollectedMetricsFor(RabbitMqName);
    }

    [Fact]
    public async Task StopAsync_WhenCalled_ShouldReturnTheCollectedMetrics()
    {
        var progress = new ProgressRecorder<DockerMonitorProgress>();
        await System.StartMonitoringAsync(progress.Report);
        await WaitForSamplesAsync(progress, minimumCount: 1);

        await System.StopMonitoringAsync();
        Asserting.That(System).HasCollectedMetricsFor(PostgresName);
        Asserting.That(System).HasCollectedMetricsFor(RabbitMqName);
    }

    [Fact]
    public async Task DockerMonitor_ShouldCollectMetricsOnEachDockerPush()
    {
        var progress = new ProgressRecorder<DockerMonitorProgress>();
        await System.StartMonitoringAsync(progress.Report);

        await WaitForSamplesAsync(progress, minimumCount: 3);
        await System.StopMonitoringAsync();

        Asserting.That(System).HasMinimumSampleCountFor(PostgresName, expectedMinimum: 3);
        Asserting.That(System).HasMinimumSampleCountFor(RabbitMqName, expectedMinimum: 3);
    }

    [Fact]
    public async Task DockerMonitor_WhenContainerDoesNotExist_ShouldFailToStartAndCollectNothing()
    {
        var progress = new ProgressRecorder<DockerMonitorProgress>();
        var nonexistentRabbitMq = RabbitMqContainerName.Parse("nonexistent-container").OrThrow();
        var nonexistentPostgres = PostgresContainerName.Parse("nonexistent-container-pg").OrThrow();
        System.UseMonitorFor(nonexistentRabbitMq, nonexistentPostgres);

        await System.StartMonitoringAsync(progress.Report);
        await System.StopMonitoringAsync();

        var rabbitMq = nonexistentRabbitMq.ToContainerName();
        var postgres = nonexistentPostgres.ToContainerName();
        Asserting.That(progress).HasReported<DockerMonitorProgress.Failed>(rabbitMq);
        Asserting.That(System).HasFailedToStartFor(rabbitMq);
        Asserting.That(System).HasFailedToStartFor(postgres);
        Asserting.That(System).HasNotCollectedMetricsFor(rabbitMq);
    }

    [Fact]
    public async Task DockerMonitor_WhenANameIsOnlyPartOfARunningContainersName_ShouldNotMeasureThatContainer()
    {
        // Docker's name filter matches "performance-tester-postgr" inside "performance-tester-postgres".
        var progress = new ProgressRecorder<DockerMonitorProgress>();
        var partialRabbitMq = RabbitMqContainerName.Parse("performance-tester-rabbit").OrThrow();
        var partialPostgres = PostgresContainerName.Parse("performance-tester-postgr").OrThrow();
        System.UseMonitorFor(partialRabbitMq, partialPostgres);

        await System.StartMonitoringAsync(progress.Report);
        await System.StopMonitoringAsync();

        var rabbitMq = partialRabbitMq.ToContainerName();
        var postgres = partialPostgres.ToContainerName();
        Asserting.That(System).HasFailedToStartFor(rabbitMq);
        Asserting.That(System).HasNotCollectedMetricsFor(rabbitMq);
        Asserting.That(System).HasNotCollectedMetricsFor(postgres);
    }

    [Fact]
    public async Task DockerMonitor_ShouldCalculateCpuPercent_WithinReasonableBounds()
    {
        var progress = new ProgressRecorder<DockerMonitorProgress>();
        await System.StartMonitoringAsync(progress.Report);

        await WaitForSamplesAsync(progress, minimumCount: 1);
        await System.StopMonitoringAsync();

        Asserting.That(System).HasValidCpuPercentagesFor(PostgresName);
        Asserting.That(System).HasValidCpuPercentagesFor(RabbitMqName);
    }

    [Fact]
    public async Task DockerMonitor_ShouldCalculateMemoryMB_WithinReasonableBounds()
    {
        var progress = new ProgressRecorder<DockerMonitorProgress>();
        await System.StartMonitoringAsync(progress.Report);

        await WaitForSamplesAsync(progress, minimumCount: 1);
        await System.StopMonitoringAsync();

        Asserting.That(System).HasValidMemoryMeasurementsFor(PostgresName);
        Asserting.That(System).HasValidMemoryMeasurementsFor(RabbitMqName);
    }

    [Fact]
    public async Task StopAsync_ShouldReturnChronologicalOrder()
    {
        var progress = new ProgressRecorder<DockerMonitorProgress>();
        await System.StartMonitoringAsync(progress.Report);

        await WaitForSamplesAsync(progress, minimumCount: 2);
        await System.StopMonitoringAsync();

        Asserting.That(System).HasMetricsInChronologicalOrderFor(PostgresName);
        Asserting.That(System).HasMetricsInChronologicalOrderFor(RabbitMqName);
    }

    [Fact]
    public async Task StopAsync_ShouldBeTimestampedWithDockersReadTimeInUtc()
    {
        // Docker's clock and the tester's are the same host clock; a second of slack covers rounding.
        var from = DateTime.UtcNow.AddSeconds(-1);
        var progress = new ProgressRecorder<DockerMonitorProgress>();
        await System.StartMonitoringAsync(progress.Report);

        await WaitForSamplesAsync(progress, minimumCount: 2);
        await System.StopMonitoringAsync();
        var to = DateTime.UtcNow.AddSeconds(1);

        Asserting.That(System).HasMetricsTimestampedInUtcBetween(PostgresName, from, to);
        Asserting.That(System).HasMetricsTimestampedInUtcBetween(RabbitMqName, from, to);
    }

    [Fact]
    public async Task DockerMonitor_ShouldReportConnectingThenConnected()
    {
        var progress = new ProgressRecorder<DockerMonitorProgress>();
        await System.StartMonitoringAsync(progress.Report);

        await progress.WaitUntilAsync(received => DockerMonitorProgressQueries.HasReported<DockerMonitorProgress.Connected>(received, PostgresName));
        await System.StopMonitoringAsync();

        Asserting.That(progress).HasReported<DockerMonitorProgress.Connecting>(PostgresName);
        Asserting.That(progress).HasReported<DockerMonitorProgress.Connected>(PostgresName);
    }

    [Fact]
    public async Task DockerMonitor_ShouldReportMonitoringCompletedWhenStopped()
    {
        var progress = new ProgressRecorder<DockerMonitorProgress>();
        await System.StartMonitoringAsync(progress.Report);
        await WaitForSamplesAsync(progress, minimumCount: 2);

        await System.StopMonitoringAsync();
        Asserting.That(progress).HasReported<DockerMonitorProgress.MonitoringCompleted>(PostgresName);
        Asserting.That(progress).HasReported<DockerMonitorProgress.MonitoringCompleted>(RabbitMqName);
    }
}
