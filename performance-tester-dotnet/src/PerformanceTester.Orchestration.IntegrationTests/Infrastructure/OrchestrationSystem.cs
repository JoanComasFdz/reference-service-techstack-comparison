using Npgsql;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.IntegrationTesting;
using PerformanceTester.IntegrationTesting.Fakes;
using Xunit.Abstractions;

namespace PerformanceTester.Orchestration.IntegrationTests.Infrastructure;

/// <summary>
/// System under test for Orchestration integration tests.
/// Provides access to:
/// - Orchestration facade (runs the Orchestrator)
/// - FakeReferenceService (answers events and HTTP calls like a reference service)
/// - IEventConsumer (direct access for testing consumer timeout behavior)
/// - Infrastructure helpers (PostgreSQL, RabbitMQ)
/// </summary>
public sealed class OrchestrationSystem : IntegrationTesting.VhostIsolatedSystem
{
    /// <summary>
    /// Database name used by all orchestration integration tests.
    /// Isolated from production database (dotnet9aot_db) to prevent test data pollution.
    /// </summary>
    public const string IntegrationTestDatabaseName = "dotnet9aot_perftest_integrationtest_db";

    public OrchestrationFacade Orchestration { get; private set; } = null!;
    public FakeReferenceService ReferenceService { get; private set; } = null!;

    protected override async Task InitializeSystemAsync()
    {
        base.Output?.WriteLine("[INIT] Starting OrchestrationSystem initialization...");
        await base.InitializeSystemAsync();
        base.Output?.WriteLine("[INIT] Base system initialized");

        // NOTE: RabbitMQ connection cleanup is now handled by vhost isolation.
        // Each test gets its own vhost, so cross-test contamination is impossible.
        base.Output?.WriteLine("[INIT] Vhost isolation enabled - skipping connection cleanup");

        // Create integration test database (idempotent - safe to call multiple times)
        base.Output?.WriteLine("[INIT] Creating integration test database...");
        try
        {
            await base.PostgreSQL.CreateTestDatabaseAsync(IntegrationTestDatabaseName);
            base.Output?.WriteLine($"[INIT] ✓ Created integration test database: {IntegrationTestDatabaseName}");
        }
        catch (Npgsql.PostgresException ex) when (ex.SqlState == "42P04")
        {
            // Database already exists - ignore
            base.Output?.WriteLine($"[INIT] ✓ Integration test database already exists: {IntegrationTestDatabaseName}");
        }

        // Initialize orchestration facade (creates IHost with all services)
        base.Output?.WriteLine("[INIT] Creating Orchestration (IHost)...");
        var rabbitMqContainerName = RabbitMqContainerName.Parse("performance-tester-rabbitmq").OrThrow();
        var postgresContainerName = PostgresContainerName.Parse("performance-tester-postgres").OrThrow();
        this.Orchestration = new OrchestrationFacade(
            postgresConnectionString: base.PostgreSQL.ConnectionString,
            rabbitMqConnectionString: base.RabbitMQ.ConnectionString,
            rabbitMqManagementPort: base.RabbitMQ.ManagementPort,
            rabbitMqContainerName: rabbitMqContainerName,
            postgresContainerName: postgresContainerName,
            output: base.Output);
        base.Output?.WriteLine("[INIT] ✓ Orchestration (IHost) created");

        // A fresh fake per test: its behaviour (failures, answered events, death) is set per test.
        if (this.ReferenceService != null)
        {
            await this.ReferenceService.DisposeAsync();
        }

        this.ReferenceService = new FakeReferenceService(
            base.Output,
            base.RabbitMQ.ConnectionString,
            database: IntegrationTestDatabaseName,
            postgresConnectionString: base.PostgreSQL.ConnectionString);

        base.Output?.WriteLine("[INIT] ✅ OrchestrationSystem initialization complete");
    }

    /// <summary>
    /// The Orchestration slice as production registers it, but pointed at a RabbitMQ that doesn't listen (port 1 on
    /// this machine). The caller disposes it.
    /// </summary>
    public OrchestrationFacade OrchestrationWithUnreachableRabbitMq()
    {
        var rabbitMqContainerName = RabbitMqContainerName.Parse("performance-tester-rabbitmq").OrThrow();
        var postgresContainerName = PostgresContainerName.Parse("performance-tester-postgres").OrThrow();
        return new OrchestrationFacade(
            postgresConnectionString: base.PostgreSQL.ConnectionString,
            rabbitMqConnectionString: "amqp://admin:admin@localhost:1",
            rabbitMqManagementPort: base.RabbitMQ.ManagementPort,
            rabbitMqContainerName: rabbitMqContainerName,
            postgresContainerName: postgresContainerName,
            output: base.Output);
    }

    public override void Dispose()
    {
        ReferenceService?.DisposeAsync().AsTask().GetAwaiter().GetResult();

        // Dispose orchestration (stops monitoring, cleans up IHost)
        Orchestration?.Dispose();

        // Call base class disposal
        base.Dispose();
    }
}
