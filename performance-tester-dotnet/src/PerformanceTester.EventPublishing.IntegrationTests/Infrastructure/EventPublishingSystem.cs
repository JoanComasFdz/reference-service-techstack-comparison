using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.IntegrationTesting.Logging;

namespace PerformanceTester.EventPublishing.IntegrationTests.Infrastructure;

/// <summary>
/// System under test for EventPublishing integration tests: the production <see cref="EventPublisher"/>, built
/// through <c>AddEventPublishing</c> and connected to the test's RabbitMQ vhost.
/// </summary>
public sealed class EventPublishingSystem : IntegrationTesting.VhostIsolatedSystem
{
    private readonly List<IHost> _hosts = [];

    /// <summary>The publisher under test, already connected.</summary>
    public EventPublisher Publisher { get; private set; } = null!;

    /// <summary>
    /// A second publisher for <paramref name="connectionString"/>, not connected, for tests of connecting and of
    /// publishing without a connection.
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
        Publisher = host.Services.GetRequiredService<EventPublisher>();
        var connected = await Publisher.ConnectAsync();
        connected.Match(
            success => Unit.Value,
            failure => throw new InvalidOperationException($"Test setup: {failure.Error}"));
    }

    public override void Dispose()
    {
        Publisher?.DisconnectAsync().GetAwaiter().GetResult();
        foreach (var host in _hosts)
        {
            host.Dispose();
        }

        base.Dispose();
    }

    private IHost BuildHost(string connectionString)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        if (base.Output != null)
        {
            builder.Logging.AddXunitOutput(base.Output);
            builder.Logging.SetMinimumLevel(LogLevel.Debug);
        }

        var rabbitMq = RabbitMqConnectionString.Parse(connectionString).OrThrow();
        builder.Services.AddEventPublishing(rabbitMq);
        var host = builder.Build();
        _hosts.Add(host);
        return host;
    }
}
