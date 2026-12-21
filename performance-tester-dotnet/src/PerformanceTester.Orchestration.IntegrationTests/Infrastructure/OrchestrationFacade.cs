using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.IntegrationTesting.Logging;
using PerformanceTester.Reporting;
using PerformanceTester.Setup.ValueObjects;
using Xunit.Abstractions;

namespace PerformanceTester.Orchestration.IntegrationTests.Infrastructure;

/// <summary>
/// The Orchestration slice as production registers it: a host with every slice, through AddOrchestration(), never
/// started (nothing in it is hosted).
/// </summary>
public sealed class OrchestrationFacade : IDisposable
{
    private IHost? _host;

    public OrchestrationFacade(
        string postgresConnectionString,
        string rabbitMqConnectionString,
        int rabbitMqManagementPort,
        RabbitMqContainerName rabbitMqContainerName,
        PostgresContainerName postgresContainerName,
        ITestOutputHelper? output)
    {
        output?.WriteLine("[ORCH] Creating Orchestration IHost...");

        output?.WriteLine("[ORCH] Creating host builder...");
        var builder = Host.CreateApplicationBuilder();
        output?.WriteLine("[ORCH] ✓ Host builder created");

        // Configure logging to test output
        output?.WriteLine("[ORCH] Configuring logging...");
        builder.Logging.ClearProviders();
        if (output != null)
        {
            builder.Logging.AddXunitOutput(output);
        }

        output?.WriteLine("[ORCH] ✓ Logging configured");

        // Single call registers ALL dependencies (Phases 1-3)
        output?.WriteLine("[ORCH] Registering services (AddOrchestration)...");
        var postgres = PostgresConnectionString.Parse(postgresConnectionString).OrThrow();
        var rabbitMq = RabbitMqConnectionString.Parse(rabbitMqConnectionString).OrThrow();
        var managementPort = Port.Parse(rabbitMqManagementPort).OrThrow();
        builder.Services.AddOrchestration(
            postgresConnectionString: postgres,
            rabbitMqConnectionString: rabbitMq,
            rabbitMqManagementPort: managementPort,
            rabbitMqContainerName: rabbitMqContainerName,
            postgresContainerName: postgresContainerName);
        output?.WriteLine("[ORCH] ✓ Services registered");

        output?.WriteLine("[ORCH] Building IHost...");
        _host = builder.Build();
        output?.WriteLine("[ORCH] ✓ IHost built");

        output?.WriteLine("[ORCH] ✅ Orchestration IHost creation complete");
    }

    /// <summary>
    /// Runs the test through the slice's <see cref="Orchestrator"/>.
    /// </summary>
    public Task<Result<TestReport, TestRunError>> RunTestAsync(
        TestConfiguration config,
        Action<TestRunProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (_host == null)
        {
            throw new InvalidOperationException("Host not initialized");
        }

        var orchestrator = _host.Services.GetRequiredService<Orchestrator>();
        return orchestrator.RunAsync(config, progress ?? (_ => { }), cancellationToken);
    }

    public void Dispose()
    {
        // Never started: nothing in it is hosted. The Orchestrator disconnected what it connected, in Teardown.
        _host?.Dispose();
    }
}
