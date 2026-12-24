using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.IntegrationTesting;

/// <summary>
/// Base class for integration tests that use PostgreSQL or RabbitMQ.
/// Starts the shared containers before each test and hands their connection details to the system.
/// Tests that need neither derive from <see cref="IntegrationTestBase{TSystem}"/> instead.
/// </summary>
public abstract class ContainerIntegrationTestBase<TSystem> : IntegrationTestBase<TSystem> where TSystem : ContainerSystem
{
    private static readonly ContainerManager s_containers = ContainerManager.Instance;

    protected ContainerIntegrationTestBase(ITestOutputHelper output)
        : base(output)
    {
    }

    /// <summary>
    /// Called before each test.
    /// Ensures containers are started.
    /// If the system supports vhost isolation, sets up a unique vhost for this test.
    /// </summary>
    public override async Task InitializeAsync()
    {
        Output.WriteLine("=== Ensuring containers started ===");
        await s_containers.EnsureStartedAsync(Output);

        var rabbitMqConnectionString = s_containers.RabbitMqConnectionString;
        if (System is VhostIsolatedSystem vhostSystem)
        {
            var testClassName = GetType().Name;
            await vhostSystem.SetUpVhostAsync(
                testClassName,
                s_containers.RabbitMqConnectionString,
                s_containers.RabbitMqManagementPort);
            Output.WriteLine($"[VHOST] Created vhost: {vhostSystem.VhostName}");

            rabbitMqConnectionString = RabbitMQ.WithVhost(rabbitMqConnectionString, vhostSystem.VhostName!);
        }

        await System.InitializeAsync(
            s_containers.PostgresConnectionString,
            rabbitMqConnectionString,
            s_containers.RabbitMqManagementPort,
            Output);
        Output.WriteLine("=== Containers ready ===");
    }

    /// <summary>
    /// Called after each test.
    /// Disposes the system, then cleans up the vhost if applicable.
    /// </summary>
    public override async Task DisposeAsync()
    {
        await base.DisposeAsync();

        if (System is VhostIsolatedSystem vhostSystem)
        {
            Output.WriteLine($"[VHOST] Tearing down vhost: {vhostSystem.VhostName}");
            await vhostSystem.TearDownVhostAsync();
        }
    }
}
