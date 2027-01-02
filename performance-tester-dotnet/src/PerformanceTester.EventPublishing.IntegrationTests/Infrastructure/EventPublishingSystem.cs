using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.IntegrationTesting.Logging;

namespace PerformanceTester.EventPublishing.IntegrationTests.Infrastructure;

/// <summary>
/// System under test for EventPublishing integration tests: a connection of the production
/// <see cref="EventPublisher"/>, built through <c>AddEventPublishing</c>, to the test's RabbitMQ vhost.
/// </summary>
public sealed class EventPublishingSystem : IntegrationTesting.VhostIsolatedSystem
{
    private readonly List<IHost> _hosts = [];

    /// <summary>The connection under test, already open.</summary>
    public PublisherConnection Publisher { get; private set; } = null!;

    /// <summary>
    /// A second publisher for <paramref name="connectionString"/>, not connected, for tests of connecting.
    /// </summary>
    public EventPublisher CreateUnconnectedPublisher(string connectionString)
    {
        var host = BuildHost(connectionString);
        return host.Services.GetRequiredService<EventPublisher>();
    }

    protected override async Task InitializeSystemAsync()
    {
        await base.InitializeSystemAsync();
        var host = BuildHost(base.RabbitMQ.ConnectionString);
        var publisher = host.Services.GetRequiredService<EventPublisher>();
        var connected = await publisher.ConnectAsync(ReferenceEvents.Exchange);
        Publisher = connected.Match(
            success => success.Value,
            failure => throw new InvalidOperationException($"Test setup: {failure.Error}"));
    }

    public override void Dispose()
    {
        Publisher?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        foreach (var host in _hosts)
        {
            host.Dispose();
        }

        base.Dispose();
    }

    private IHost BuildHost(string connectionString)
    {
        var builder = TestHosts.CreateBuilder(base.Output);

        var rabbitMq = RabbitMqConnectionString.Parse(connectionString).OrThrow();
        builder.Services.AddEventPublishing(rabbitMq);
        var host = builder.Build();
        _hosts.Add(host);
        return host;
    }
}
