using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Recordings;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.IntegrationTesting.Logging;
using SystemBase = PerformanceTester.IntegrationTesting.ContainerSystem;

namespace PerformanceTester.DockerMonitoring.IntegrationTests.Infrastructure;

/// <summary>
/// System under test for Docker monitoring integration tests: the production <see cref="DockerMonitor"/> for the test
/// PostgreSQL and RabbitMQ containers. The host is only built, for DI and logging, and never started: a recording runs
/// from <see cref="StartMonitoringAsync"/> to <see cref="StopMonitoringAsync"/>, which keep what they returned for the
/// assertions.
/// </summary>
public sealed class DockerMonitoringSystem : SystemBase
{
    private IHost? _host;

    public static readonly PostgresContainerName PostgresName = PostgresContainerName.Parse("performance-tester-postgres").OrThrow();
    public static readonly RabbitMqContainerName RabbitMqName = RabbitMqContainerName.Parse("performance-tester-rabbitmq").OrThrow();

    /// <summary>The production monitor, resolved from DI.</summary>
    public DockerMonitor Monitor { get; private set; } = null!;

    /// <summary>What the last <see cref="StartMonitoringAsync"/> returned.</summary>
    public Result<Recording<IReadOnlyList<DockerMetrics>>, string> Started { get; private set; } =
        new Result<Recording<IReadOnlyList<DockerMetrics>>, string>.Failure("Not started");

    /// <summary>What the last <see cref="StopMonitoringAsync"/> returned; none before it, or when the start failed.</summary>
    public IReadOnlyList<DockerMetrics> Samples { get; private set; } = [];

    /// <summary>The samples of <paramref name="containerName"/>, oldest first.</summary>
    public IReadOnlyList<DockerMetrics> ReadSamples(ContainerName containerName) =>
        Samples.Where(sample => sample.ContainerName.Value == containerName.Value).ToList();

    /// <summary>
    /// Builds the monitor for the PostgreSQL and RabbitMQ containers.
    /// </summary>
    protected override async Task InitializeSystemAsync()
    {
        await base.InitializeSystemAsync();
        UseMonitorFor(RabbitMqName, PostgresName);
    }

    /// <summary>
    /// Replaces <see cref="Monitor"/> with one for other containers, as production registers it.
    /// </summary>
    public void UseMonitorFor(RabbitMqContainerName rabbitMqName, PostgresContainerName postgresName)
    {
        _host?.Dispose();
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        if (base.Output != null)
        {
            builder.Logging.AddXunitOutput(base.Output);
        }

        builder.Services.AddDockerMonitoring(rabbitMqName, postgresName);
        _host = builder.Build();
        Monitor = _host.Services.GetRequiredService<DockerMonitor>();
    }

    /// <summary>
    /// Starts a recording, reporting to <paramref name="reportProgress"/>.
    /// </summary>
    public async Task StartMonitoringAsync(Action<DockerMonitorProgress> reportProgress)
    {
        Started = await Monitor.StartAsync(reportProgress);
    }

    /// <summary>
    /// Stops the recording, when it started, and keeps its samples.
    /// </summary>
    public async Task StopMonitoringAsync()
    {
        Samples = await Started.Match(
            success => success.Value.StopAsync(),
            failure => Task.FromResult<IReadOnlyList<DockerMetrics>>([]));
    }

    /// <summary>
    /// Disposes the host.
    /// </summary>
    public override void Dispose()
    {
        Started.Tap(recording => recording.DisposeAsync().AsTask().GetAwaiter().GetResult());
        _host?.Dispose();
        _host = null;
        base.Dispose();
    }
}
