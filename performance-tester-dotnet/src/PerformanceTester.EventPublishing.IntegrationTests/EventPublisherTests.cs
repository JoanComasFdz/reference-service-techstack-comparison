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
    public async Task PublishEventsAsync_WhenPublishing10Events_ShouldSucceed()
    {
        var eventCount = EventCount.Parse(10).OrThrow();
        await Asserting.That(System.Publisher).PublishesEvents(eventCount);
    }

    [Fact]
    public async Task PublishEventsAsync_WhenPublishing500Events_ShouldHaveReasonableThroughput()
    {
        // Pipelined publishing manages far more than 500 events/sec.
        var eventCount = EventCount.Parse(500).OrThrow();
        await Asserting.That(System.Publisher).PublishesEventsAtLeastAt(eventCount, minimumEventsPerSecond: 500.0);
    }

    [Fact]
    public async Task PublishEventsAsync_WhenPublishingNoEvents_ShouldSucceedWithZeroThroughput()
    {
        await Asserting.That(System.Publisher).PublishesNothing();
    }

    [Fact]
    public async Task PublishEventsAsync_WhenPublishing_ShouldCreateMessagesInRabbitMQ()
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
    public async Task PublishEventsAsync_WhenCalledTwice_ShouldPublishTheSameDevicesAndStatusChanges()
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
    public async Task PublishEventsAsync_WhenCancelled_ShouldThrowOperationCanceledException()
    {
        // A large count, so the cancellation happens while publishing.
        var largeEventCount = EventCount.Parse(10000).OrThrow();
        using var cts = new CancellationTokenSource();
        cts.CancelAfter(TimeSpan.FromMilliseconds(100));
        await Asserting.That(System.Publisher).ThrowsOperationCanceledWhilePublishing(largeEventCount, cts.Token);
    }

    [Fact]
    public async Task PublishEventsAsync_WhenNotConnected_ShouldThrowInvalidOperationException()
    {
        var publisher = System.CreateUnconnectedPublisher(System.RabbitMQ.ConnectionString);
        await Asserting.That(publisher).ThrowsNotConnectedWhenPublishing();
    }

    [Fact]
    public async Task PublishEventsAsync_AfterDisconnecting_ShouldThrowInvalidOperationException()
    {
        var publisher = System.CreateUnconnectedPublisher(System.RabbitMQ.ConnectionString);
        await Asserting.That(publisher).Connects();
        await publisher.DisconnectAsync();
        await publisher.DisconnectAsync(); // a second disconnect does nothing
        await Asserting.That(publisher).ThrowsNotConnectedWhenPublishing();
    }

    [Fact]
    public async Task ConnectAsync_WhenAlreadyConnected_ShouldSucceed()
    {
        await Asserting.That(System.Publisher).Connects();
    }

    [Fact]
    public async Task ConnectAsync_WhenBrokerIsUnreachable_ShouldReturnFailure()
    {
        var publisher = System.CreateUnconnectedPublisher(UnreachableBroker);
        await Asserting.That(publisher).FailsToConnect();
    }
}
