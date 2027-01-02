using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PerformanceTester.EventPublishing;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.IntegrationTesting;
using PerformanceTester.IntegrationTesting.Logging;

namespace PerformanceTester.EventConsuming.IntegrationTests.Infrastructure;

/// <summary>
/// System under test for EventConsuming integration tests.
/// Extends base System class and adds EventConsuming facade for accessing production services.
/// Also includes EventPublisher for test setup (publishing CloudEvents to consume).
/// </summary>
public sealed class EventConsumingSystem : IntegrationTesting.VhostIsolatedSystem
{
    private IHost? _eventPublisherHost;

    /// <summary>
    /// EventConsuming facade providing access to all EventConsuming services via DI.
    /// Accessed as: System.EventConsuming.Consumer
    /// </summary>
    public EventConsuming EventConsuming { get; private set; } = null!;

    /// <summary>
    /// A connection of the production EventPublisher, for test setup (publishing CloudEvents to consume).
    /// </summary>
    public PublisherConnection Publisher { get; private set; } = null!;

    /// <summary>
    /// Publishes <paramref name="count"/> CloudEvents to RabbitMQ for test setup. Fails the test if publishing fails.
    /// </summary>
    public async Task PublishEvents(EventCount count, CancellationToken cancellationToken = default)
    {
        var published = await Publisher.PublishEventsAsync(count, ReferenceEvents.StatusChange, cancellationToken);
        published.Match(
            success => Unit.Value,
            failure => throw new InvalidOperationException($"Test setup: {failure.Error}"));
    }

    /// <summary>
    /// Creates an EventConsuming facade with the specified queue name.
    /// Call this in your test setup with a unique queue name for parallel test execution.
    /// </summary>
    public void CreateEventConsuming(string queueName)
    {
        this.EventConsuming = new EventConsuming(
            base.RabbitMQ.ConnectionString,
            queueName: queueName,
            base.Output);
    }

    /// <summary>
    /// Creates an EventConsuming facade pointed at a RabbitMQ that doesn't listen (port 1 on this machine).
    /// </summary>
    public void CreateEventConsumingWithUnreachableRabbitMq(string queueName)
    {
        this.EventConsuming = new EventConsuming(
            "amqp://admin:admin@localhost:1",
            queueName: queueName,
            base.Output);
    }

    protected override async Task InitializeSystemAsync()
    {
        await base.InitializeSystemAsync();

        // Create production EventPublisher via DI for test setup
        var builder = TestHosts.CreateBuilder(base.Output);

        // Register EventPublishing production services
        var connectionString = RabbitMqConnectionString.Parse(base.RabbitMQ.ConnectionString).OrThrow();
        builder.Services.AddEventPublishing(connectionString);

        _eventPublisherHost = builder.Build();

        var eventPublisher = _eventPublisherHost.Services.GetRequiredService<EventPublisher>();
        var connected = await eventPublisher.ConnectAsync(ReferenceEvents.Exchange);
        this.Publisher = connected.Match(
            success => success.Value,
            failure => throw new InvalidOperationException($"Test setup: {failure.Error}"));
    }

    public override void Dispose()
    {
        EventConsuming?.Dispose();
        Publisher?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        _eventPublisherHost?.Dispose();
        base.Dispose();
    }
}
