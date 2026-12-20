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
    /// The process, Docker and system monitors start deferred: they run as hosted services but sample only once the
    /// Orchestrator calls their StartMonitoringAsync, in EventTest (the process monitor with the process ID that Setup
    /// found).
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

        // Docker monitoring: one monitor per container, deferred start like process and system monitoring
        services.AddDockerMonitoring(rabbitMqContainerName, postgresContainerName);

        services.AddApiLoadTesting();

        // Process monitoring - deferred start pattern (no processId parameter)
        // The actual process ID is provided via StartMonitoringAsync() after host starts
        services.AddProcessMonitoring();

        // System-wide monitoring - deferred start pattern
        // Monitors CPU and memory at system level (not per-process)
        services.AddSystemMonitoring();

        // Reporting
        services.AddReporting();

        // Configure host options
        services.Configure<HostOptions>(options =>
        {
            options.ShutdownTimeout = TimeSpan.FromSeconds(60);
        });

        services.AddSingleton(sp =>
        {
            var serviceDiscovery = sp.GetRequiredService<ServiceDiscovery>();
            var databaseCleaner = sp.GetRequiredService<DatabaseCleaner>();
            var queueCleaner = sp.GetRequiredService<QueueCleaner>();
            var eventPublisher = sp.GetRequiredService<EventPublisher>();
            var eventConsumer = sp.GetRequiredService<EventConsumer>();
            var processMonitor = sp.GetRequiredService<ProcessMonitor>();
            var systemMonitor = sp.GetRequiredService<SystemMonitor>();
            var dockerMonitor = sp.GetRequiredService<DockerMonitor>();
            var apiLoadTester = sp.GetRequiredService<ApiLoadTester>();
            var apiWarmup = sp.GetRequiredService<ApiWarmup>();
            var machineDetector = sp.GetRequiredService<IMachineDetector>();
            var reportGenerator = sp.GetRequiredService<ReportGenerator>();
            var chartGenerator = sp.GetRequiredService<ChartGenerator>();
            var host = sp.GetRequiredService<IHost>();
            var logger = sp.GetRequiredService<ILogger<Orchestrator>>();
            return new Orchestrator(
                serviceDiscovery,
                databaseCleaner,
                queueCleaner,
                eventPublisher,
                eventConsumer,
                processMonitor,
                systemMonitor,
                dockerMonitor,
                apiLoadTester,
                apiWarmup,
                machineDetector,
                reportGenerator,
                chartGenerator,
                host,
                logger);
        });

        return services;
    }
}
