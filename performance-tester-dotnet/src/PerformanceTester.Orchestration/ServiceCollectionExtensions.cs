using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PerformanceTester.ApiLoadTesting;
using PerformanceTester.DockerMonitoring;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.EventConsuming;
using PerformanceTester.EventPublishing;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.ProcessMonitoring;
using PerformanceTester.Reporting;
using PerformanceTester.Setup;
using PerformanceTester.Setup.ValueObjects;
using PerformanceTester.SystemMonitoring;

namespace PerformanceTester.Orchestration;

/// <summary>
/// Extension methods for registering Orchestration services with dependency injection.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="Orchestrator"/> as a singleton, and every slice it composes.
    /// </summary>
    /// <param name="services">Service collection</param>
    /// <param name="postgresConnectionString">PostgreSQL connection string</param>
    /// <param name="rabbitMqConnectionString">RabbitMQ connection string</param>
    /// <param name="rabbitMqManagementPort">RabbitMQ Management API port, on the connection string's host (Setup purges the queues through it).</param>
    /// <param name="rabbitMqContainerName">RabbitMQ container name for monitoring.</param>
    /// <param name="postgresContainerName">PostgreSQL container name for monitoring.</param>
    /// <returns>The service collection for chaining.</returns>
    /// <remarks>
    /// <para>
    /// This method orchestrates registration of all performance testing infrastructure:
    /// </para>
    /// <list type="bullet">
    /// <item><description>Setup (ServiceDiscovery, DatabaseCleaner, QueueCleaner)</description></item>
    /// <item><description>Data collection (EventPublishing, EventConsuming, ApiLoadTesting, ProcessMonitoring, DockerMonitoring, SystemMonitoring)</description></item>
    /// <item><description>Reporting (system info, report files, chart)</description></item>
    /// </list>
    /// <para>
    /// The process, Docker and system monitors are plain singletons: the Orchestrator starts their recordings in
    /// EventTest (the process monitor's with the process ID that Setup found) and stops them after WriteApiTest. The
    /// event consumer is the one hosted service.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddOrchestration(
        this IServiceCollection services,
        PostgresConnectionString postgresConnectionString,
        RabbitMqConnectionString rabbitMqConnectionString,
        Port rabbitMqManagementPort,
        RabbitMqContainerName rabbitMqContainerName,
        PostgresContainerName postgresContainerName)
    {
        // Setup
        services.AddSetup(
            postgresConnectionString: postgresConnectionString,
            rabbitMqConnectionString: rabbitMqConnectionString,
            rabbitMqManagementPort: rabbitMqManagementPort);

        // Data-collection slices
        services.AddEventPublishing(rabbitMqConnectionString);
        services.AddEventConsuming(rabbitMqConnectionString);

        // Docker monitoring: one monitor per container
        services.AddDockerMonitoring(rabbitMqContainerName, postgresContainerName);

        services.AddApiLoadTesting();

        // Process monitoring: the process ID is given to StartAsync, once Setup found it
        services.AddProcessMonitoring();

        // System-wide monitoring: the machine's CPU and memory
        services.AddSystemMonitoring();

        // Reporting
        services.AddReporting();

        // Configure host options
        services.Configure<HostOptions>(options =>
        {
            options.ShutdownTimeout = TimeSpan.FromSeconds(60);
        });

        services.AddSingleton<Orchestrator>();

        return services;
    }
}
