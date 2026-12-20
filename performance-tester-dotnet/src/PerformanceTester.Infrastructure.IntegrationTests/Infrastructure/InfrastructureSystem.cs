using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.IntegrationTesting.Logging;

namespace PerformanceTester.Infrastructure.IntegrationTests.Infrastructure;

/// <summary>
/// System under test for Infrastructure integration tests: the production <see cref="ServiceDiscovery"/>,
/// <see cref="DatabaseCleaner"/> and <see cref="QueueCleaner"/>, built through <c>AddInfrastructure</c> against the
/// test's PostgreSQL and RabbitMQ vhost.
/// </summary>
public sealed class InfrastructureSystem : IntegrationTesting.VhostIsolatedSystem
{
    private readonly List<IHost> _hosts = [];

    /// <summary>Finds the process listening on a port.</summary>
    public ServiceDiscovery ServiceDiscovery { get; private set; } = null!;

    /// <summary>Empties the test's databases.</summary>
    public DatabaseCleaner DatabaseCleaner { get; private set; } = null!;

    /// <summary>Empties the queues of the test's vhost.</summary>
    public QueueCleaner QueueCleaner { get; private set; } = null!;

    /// <summary>
    /// A second set of services, for tests of unreachable servers: built for <paramref name="postgresConnectionString"/>
    /// and for the test's RabbitMQ with the Management API on <paramref name="managementPort"/>.
    /// </summary>
    public IServiceProvider BuildServices(string postgresConnectionString, int managementPort)
    {
        var port = Port.Parse(managementPort).OrThrow();
        var host = BuildHost(postgresConnectionString, port);
        return host.Services;
    }

    protected override async Task InitializeSystemAsync()
    {
        await base.InitializeSystemAsync();
        Port? managementPort = base.RabbitMQ.ManagementPort is { } p ? Port.Parse(p).OrThrow() : null;
        var host = BuildHost(base.PostgreSQL.ConnectionString, managementPort);
        ServiceDiscovery = host.Services.GetRequiredService<ServiceDiscovery>();
        DatabaseCleaner = host.Services.GetRequiredService<DatabaseCleaner>();
        QueueCleaner = host.Services.GetRequiredService<QueueCleaner>();
    }

    public override void Dispose()
    {
        foreach (var host in _hosts)
        {
            host.Dispose();
        }

        base.Dispose();
    }

    private IHost BuildHost(string postgresConnectionString, Port? managementPort)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        if (base.Output != null)
        {
            builder.Logging.AddXunitOutput(base.Output);
            builder.Logging.SetMinimumLevel(LogLevel.Debug);
        }

        var postgres = PostgresConnectionString.Parse(postgresConnectionString).OrThrow();
        var rabbitMq = RabbitMqConnectionString.Parse(base.RabbitMQ.ConnectionString).OrThrow();
        builder.Services.AddInfrastructure(postgres, rabbitMq, managementPort);
        var host = builder.Build();
        _hosts.Add(host);
        return host;
    }
}
