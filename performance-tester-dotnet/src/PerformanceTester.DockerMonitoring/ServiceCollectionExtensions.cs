using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PerformanceTester.DockerMonitoring.Monitoring;
using PerformanceTester.DockerMonitoring.Stats;
using PerformanceTester.DockerMonitoring.ValueObjects;

namespace PerformanceTester.DockerMonitoring;

/// <summary>
/// Registers the DockerMonitoring slice.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="DockerMonitor"/> as a singleton and as a hosted service, monitoring the RabbitMQ and
    /// PostgreSQL containers. It starts with the host and waits for <see cref="DockerMonitor.StartMonitoringAsync"/>.
    /// </summary>
    /// <param name="services">Service collection.</param>
    /// <param name="rabbitMqContainerName">RabbitMQ container to monitor.</param>
    /// <param name="postgresContainerName">PostgreSQL container to monitor.</param>
    /// <returns>The service collection, for chaining.</returns>
    public static IServiceCollection AddDockerMonitoring(
        this IServiceCollection services,
        RabbitMqContainerName rabbitMqContainerName,
        PostgresContainerName postgresContainerName)
    {
        services.AddSingleton<DockerStatsClient>();
        services.AddSingleton(sp =>
        {
            var client = sp.GetRequiredService<DockerStatsClient>();
            var logger = sp.GetRequiredService<ILogger<DockerMonitor>>();
            var rabbitMq = new ContainerMonitor(rabbitMqContainerName, client, logger);
            var postgres = new ContainerMonitor(postgresContainerName, client, logger);
            IReadOnlyList<ContainerMonitor> containers = [rabbitMq, postgres];
            return new DockerMonitor(containers, logger);
        });
        services.AddHostedService(sp => sp.GetRequiredService<DockerMonitor>());

        return services;
    }
}
