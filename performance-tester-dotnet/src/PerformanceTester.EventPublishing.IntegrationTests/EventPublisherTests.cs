using JoanComasFdz.AssertingThat;
using PerformanceTester.EventPublishing.IntegrationTests.Infrastructure;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using RabbitMQ.Client;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.EventPublishing.IntegrationTests;

public sealed class EventPublisherTests(ITestOutputHelper output) : IntegrationTest(output)
{
    // Nothing listens on port 1, so connecting there is refused straight away.
    private const string UnreachableBroker = "amqp://guest:guest@localhost:1";

    [Fact]
    public async Task Publishing10Events_Succeeds()
    {
        var eventCount = EventCount.Parse(10).OrThrow();
        await Asserting.That(System.Publisher).PublishesEvents(eventCount);
    }

    [Fact]
    public async Task Publishing500Events_HasAReasonableThroughput()
    {
        // Pipelined publishing manages far more than 500 events/sec.
        var eventCount = EventCount.Parse(500).OrThrow();
        await Asserting.That(System.Publisher).PublishesEventsAtLeastAt(eventCount, minimumEventsPerSecond: 500.0);
    }

    [Fact]
    public async Task PublishingNoEvents_SucceedsWithZeroThroughput()
    {
        await Asserting.That(System.Publisher).PublishesNothing();
    }

    [Fact]
    public async Task PublishingEvents_PutsTheirMessagesInRabbitMq()
    {
        // Arrange: a queue bound to the exchange, empty
        var eventCount = EventCount.Parse(5).OrThrow();
        const string queueName = "instrument.status.changed";
        const string exchangeName = "referenceservice.comparison";
        const string routingKey = "instrument.status.changed";
        var brokerUri = new Uri(System.RabbitMQ.ConnectionString);
        var factory = new ConnectionFactory { Uri = brokerUri };
        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();
        await channel.ExchangeDeclareAsync(exchangeName, "topic", durable: true, autoDelete: false);
        await channel.QueueDeclareAsync(queueName, durable: true, exclusive: false, autoDelete: false);
        await channel.QueueBindAsync(queueName, exchangeName, routingKey);
        await channel.QueuePurgeAsync(queueName);

        // Act
        await Asserting.That(System.Publisher).PublishesEvents(eventCount);

        // Assert: the messages reached the queue
        await Asserting.That(System.RabbitMQ).QueueHoldsAtLeast(queueName, eventCount);
    }

    [Fact]
    public async Task PublishingTwice_PublishesTheSameDevicesAndStatusChanges()
    {
        // Arrange: a queue bound to the exchange, empty
        var eventCount = EventCount.Parse(50).OrThrow();
        const string queueName = "instrument.status.changed.same-content";
        const string exchangeName = "referenceservice.comparison";
        const string routingKey = "instrument.status.changed";
        var brokerUri = new Uri(System.RabbitMQ.ConnectionString);
        var factory = new ConnectionFactory { Uri = brokerUri };
        await using var connection = await factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();
        await channel.ExchangeDeclareAsync(exchangeName, "topic", durable: true, autoDelete: false);
        await channel.QueueDeclareAsync(queueName, durable: true, exclusive: false, autoDelete: false);
        await channel.QueueBindAsync(queueName, exchangeName, routingKey);
        await channel.QueuePurgeAsync(queueName);

        // Act & Assert: every service is measured with the same events
        await Asserting.That(System.Publisher).PublishesTheSameContentEveryCall(channel, queueName, eventCount);
    }

    [Fact]
    public async Task ACancelledPublish_ThrowsOperationCanceledException()
    {
        // A large count, so the cancellation happens while publishing.
        var largeEventCount = EventCount.Parse(10000).OrThrow();
        using var cts = new CancellationTokenSource();
        cts.CancelAfter(TimeSpan.FromMilliseconds(100));
        await Asserting.That(System.Publisher).ThrowsOperationCanceledWhilePublishing(largeEventCount, cts.Token);
    }

    [Fact]
    public async Task PublishingWhenNotConnected_ThrowsInvalidOperationException()
    {
        var publisher = System.CreateUnconnectedPublisher(System.RabbitMQ.ConnectionString);
        await Asserting.That(publisher).ThrowsNotConnectedWhenPublishing();
    }

    [Fact]
    public async Task PublishingAfterDisconnecting_ThrowsInvalidOperationException()
    {
        var publisher = System.CreateUnconnectedPublisher(System.RabbitMQ.ConnectionString);
        await Asserting.That(publisher).Connects();
        await publisher.DisconnectAsync();
        await publisher.DisconnectAsync(); // a second disconnect does nothing
        await Asserting.That(publisher).ThrowsNotConnectedWhenPublishing();
    }

    [Fact]
    public async Task ConnectingWhenAlreadyConnected_Succeeds()
    {
        await Asserting.That(System.Publisher).Connects();
    }

    [Fact]
    public async Task ConnectingToAnUnreachableBroker_Fails()
    {
        var publisher = System.CreateUnconnectedPublisher(UnreachableBroker);
        await Asserting.That(publisher).FailsToConnect();
    }
}
