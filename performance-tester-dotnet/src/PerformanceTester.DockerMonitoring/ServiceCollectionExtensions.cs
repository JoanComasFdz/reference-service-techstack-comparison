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
    /// Registers <see cref="DockerMonitor"/> as a singleton, monitoring the RabbitMQ and PostgreSQL containers. Each
    /// <see cref="DockerMonitor.StartAsync"/> starts a recording of both.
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
            var rabbitMqName = rabbitMqContainerName.ToContainerName();
            var postgresName = postgresContainerName.ToContainerName();
            var rabbitMq = new ContainerMonitor(rabbitMqName, client, logger);
            var postgres = new ContainerMonitor(postgresName, client, logger);
            IReadOnlyList<ContainerMonitor> containers = [rabbitMq, postgres];
            return new DockerMonitor(containers, logger);
        });

        return services;
    }
}
