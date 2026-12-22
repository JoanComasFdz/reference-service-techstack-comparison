using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PerformanceTester.ApiLoadTesting;
using PerformanceTester.DockerMonitoring;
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
    /// <param name="postgres">The PostgreSQL server; its connection string is built here.</param>
    /// <param name="rabbitMqConnectionString">RabbitMQ connection string</param>
    /// <param name="rabbitMqManagementPort">RabbitMQ Management API port, on the connection string's host (Setup purges the queues through it).</param>
    /// <param name="containers">The RabbitMQ and PostgreSQL containers to monitor.</param>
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
    /// event consumer is too: the Orchestrator connects it in Setup and disconnects it in Teardown. Nothing is hosted, so
    /// the host it is resolved from is never started.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddOrchestration(
        this IServiceCollection services,
        PostgresServer postgres,
        RabbitMqConnectionString rabbitMqConnectionString,
        Port rabbitMqManagementPort,
        MonitoredContainers containers)
    {
        var postgresConnectionString = PostgresConnectionString.From(postgres.Host, postgres.Port, postgres.Database, postgres.Username, postgres.Password);

        // Setup
        services.AddSetup(
            postgresConnectionString: postgresConnectionString,
            rabbitMqConnectionString: rabbitMqConnectionString,
            rabbitMqManagementPort: rabbitMqManagementPort);

        // Data-collection slices
        services.AddEventPublishing(rabbitMqConnectionString);
        services.AddEventConsuming(rabbitMqConnectionString);

        // Docker monitoring: one monitor per container
        services.AddDockerMonitoring(containers.RabbitMqName, containers.PostgresName);

        services.AddApiLoadTesting();

        // Process monitoring: the process ID is given to StartAsync, once Setup found it
        services.AddProcessMonitoring();

        // System-wide monitoring: the machine's CPU and memory
        services.AddSystemMonitoring();

        // Reporting
        services.AddReporting();

        services.AddSingleton<Orchestrator>();

        return services;
    }
}
