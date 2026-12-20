using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.IntegrationTesting.Logging;
using SystemBase = PerformanceTester.IntegrationTesting.ContainerSystem;

namespace PerformanceTester.DockerMonitoring.IntegrationTests.Infrastructure;

/// <summary>
/// System under test for Docker monitoring integration tests: a host with the production
/// <see cref="DockerMonitor"/> for the test PostgreSQL and RabbitMQ containers.
/// </summary>
public sealed class DockerMonitoringSystem : SystemBase
{
    private IHost? _host;

    public static readonly PostgresContainerName PostgresName = PostgresContainerName.Parse("performance-tester-postgres").OrThrow();
    public static readonly RabbitMqContainerName RabbitMqName = RabbitMqContainerName.Parse("performance-tester-rabbitmq").OrThrow();

    /// <summary>The production monitor, resolved from DI.</summary>
    public DockerMonitor Monitor { get; private set; } = null!;

    /// <summary>
    /// Builds the host with Docker monitoring for the PostgreSQL and RabbitMQ containers.
    /// </summary>
    protected override async Task InitializeSystemAsync()
    {
        await base.InitializeSystemAsync();

        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        if (base.Output != null)
        {
            builder.Logging.AddXunitOutput(base.Output);
        }

        builder.Services.AddDockerMonitoring(RabbitMqName, PostgresName);
        builder.Services.Configure<HostOptions>(options =>
        {
            options.ShutdownTimeout = TimeSpan.FromSeconds(30);
        });

        _host = builder.Build();
        Monitor = _host.Services.GetRequiredService<DockerMonitor>();
    }

    /// <summary>
    /// Starts the host and monitoring, reporting to <paramref name="reportProgress"/>.
    /// </summary>
    public async Task<Result<Unit, string>> StartMonitoringAsync(Action<DockerMonitorProgress> reportProgress)
    {
        if (_host == null)
        {
            throw new InvalidOperationException("System not initialized");
        }

        await _host.StartAsync();
        return await Monitor.StartMonitoringAsync(reportProgress);
    }

    /// <summary>
    /// Stops the host, which ends monitoring.
    /// </summary>
    public async Task StopMonitoringAsync()
    {
        if (_host == null)
        {
            return;
        }

        await _host.StopAsync();
    }

    /// <summary>
    /// Disposes the host.
    /// </summary>
    public override void Dispose()
    {
        if (_host != null)
        {
            try
            {
                StopMonitoringAsync().GetAwaiter().GetResult();
            }
            catch
            {
                // Ignore errors
            }

            _host.Dispose();
            _host = null;
        }

        base.Dispose();
    }
}
