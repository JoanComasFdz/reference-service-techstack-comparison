using Microsoft.Extensions.Logging;
using PerformanceTester.EventConsuming.RabbitMq;
using PerformanceTester.EventConsuming.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Messaging;
using PerformanceTester.Infrastructure.ValueObjects;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitMQ.Client.Exceptions;

namespace PerformanceTester.EventConsuming;

/// <summary>
/// Connects to RabbitMQ to consume the events the service under test publishes after processing each one:
/// <see cref="ConnectAsync"/> returns the <see cref="ConsumerConnection"/> that counts them and measures their
/// throughput, and closes when disposed.
/// </summary>
public sealed partial class EventConsumer
{
    [LoggerMessage(Level = LogLevel.Information, Message = "EventConsumer connecting to RabbitMQ at {ConnectionString}")]
    private partial void LogConnecting(RabbitMqConnectionString connectionString);

    [LoggerMessage(Level = LogLevel.Information, Message = "✓ Consuming queue '{QueueName}', bound to '{Exchange}' with routing key '{RoutingKey}'")]
    private partial void LogConsuming(QueueName queueName, ExchangeName exchange, RoutingKey routingKey);

    /// <summary>The queue the consumer declares and reads, unless <c>AddEventConsuming</c> is given another.</summary>
    public const string DefaultQueueName = "performancetesterdotnet";

    private readonly RabbitMqConnectionString _connectionString;
    private readonly QueueName _queueName;
    private readonly ILogger<EventConsumer> _logger;

    internal EventConsumer(RabbitMqConnectionString connectionString, QueueName queueName, ILogger<EventConsumer> logger)
    {
        _connectionString = connectionString;
        _queueName = queueName;
        _logger = logger;
    }

    /// <summary>
    /// Connects to RabbitMQ, declares <paramref name="events"/>' exchange (a durable topic exchange,
    /// <see cref="TopicExchange"/>) and the queue, binds the queue with their routing key, and starts consuming: events
    /// published after this returns are counted. Each call opens a connection of its own.
    /// </summary>
    /// <param name="events">The service's events to count.</param>
    /// <param name="cancellationToken">Cancels connecting.</param>
    /// <returns>
    /// The open connection, which the caller disposes; or a failure when RabbitMQ can't be reached or closes the
    /// connection.
    /// </returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public async Task<Result<ConsumerConnection, string>> ConnectAsync(
        ServiceEvents events,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var consumer = await OpenAsync(events, cancellationToken);
            return new Result<ConsumerConnection, string>.Success(consumer);
        }
        catch (BrokerUnreachableException ex)
        {
            return new Result<ConsumerConnection, string>.Failure($"RabbitMQ can't be reached: {ex.Message}");
        }
        catch (Exception ex) when (BrokerErrors.IsClosed(ex))
        {
            return new Result<ConsumerConnection, string>.Failure($"RabbitMQ closed the connection: {ex.Message}");
        }
    }

    private async Task<ConsumerConnection> OpenAsync(ServiceEvents events, CancellationToken cancellationToken)
    {
        LogConnecting(_connectionString);
        var factory = new ConnectionFactory { Uri = _connectionString.ToUri() };
        var connection = await factory.CreateConnectionAsync(cancellationToken);
        var deliveries = new Deliveries(_logger);
        var channel = await ChannelOpening.OpenOrCloseAsync(
            connection,
            (opened, ct) => SubscribeAsync(opened, events, deliveries, ct),
            cancellationToken);
        var open = new ChannelConnection<IConnection, IChannel>(connection, channel);
        LogConsuming(_queueName, events.Exchange, events.RoutingKey);
        return new ConsumerConnection(open, deliveries, _logger);
    }

    private async Task<IChannel> SubscribeAsync(
        IConnection connection,
        ServiceEvents events,
        Deliveries deliveries,
        CancellationToken cancellationToken)
    {
        var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
        await channel.ExchangeDeclareAsync(
            exchange: events.Exchange.Value,
            type: TopicExchange.Type,
            durable: TopicExchange.Durable,
            autoDelete: TopicExchange.AutoDelete,
            arguments: null,
            cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(
            queue: _queueName.Value,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);
        await channel.QueueBindAsync(
            queue: _queueName.Value,
            exchange: events.Exchange.Value,
            routingKey: events.RoutingKey.Value,
            arguments: null,
            cancellationToken: cancellationToken);
        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: Prefetch.Count,
            global: false,
            cancellationToken: cancellationToken);
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += deliveries.OnMessageReceivedAsync;
        await channel.BasicConsumeAsync(
            queue: _queueName.Value,
            autoAck: false,
            consumer: consumer,
            cancellationToken: cancellationToken);
        return channel;
    }
}
