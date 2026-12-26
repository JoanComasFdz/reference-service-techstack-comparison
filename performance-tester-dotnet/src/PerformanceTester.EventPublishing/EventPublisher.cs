using Microsoft.Extensions.Logging;
using PerformanceTester.EventPublishing.CloudEvents;
using PerformanceTester.EventPublishing.RabbitMq;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Messaging;
using PerformanceTester.Infrastructure.ValueObjects;
using RabbitMQ.Client;

namespace PerformanceTester.EventPublishing;

/// <summary>
/// Connects to RabbitMQ to publish <c>instrument.status.changed</c> CloudEvents: <see cref="ConnectAsync"/> returns the
/// <see cref="PublisherConnection"/> that publishes them, and closes when disposed.
/// </summary>
public sealed partial class EventPublisher
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Connecting to RabbitMQ at {ConnectionString}")]
    private partial void LogConnecting(RabbitMqConnectionString connectionString);

    [LoggerMessage(Level = LogLevel.Information, Message = "RabbitMQ publisher channel created and exchange '{Exchange}' declared")]
    private partial void LogChannelOpened(string exchange);

    /// <summary>The CloudEvents <c>type</c> of the events published, also their routing key.</summary>
    public const string EventType = InstrumentStatusChangedEvent.Type;

    private readonly RabbitMqConnectionString _connectionString;
    private readonly ILogger<EventPublisher> _logger;

    internal EventPublisher(RabbitMqConnectionString connectionString, ILogger<EventPublisher> logger)
    {
        _connectionString = connectionString;
        _logger = logger;
    }

    /// <summary>
    /// Connects to RabbitMQ, opens the publishing channel and declares the exchange. Each call opens a connection of
    /// its own.
    /// </summary>
    /// <returns>
    /// The open connection, which the caller disposes; or a failure when the broker can't be reached, refuses the
    /// credentials, or closes the connection.
    /// </returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public async Task<Result<PublisherConnection, string>> ConnectAsync(CancellationToken cancellationToken = default)
    {
        LogConnecting(_connectionString);
        var factory = new ConnectionFactory { Uri = _connectionString.ToUri() };
        try
        {
            var connection = await factory.CreateConnectionAsync(cancellationToken);
            var channel = await ChannelOpening.OpenOrCloseAsync(connection, OpenChannelAsync, cancellationToken);
            var open = new ChannelConnection<IConnection, IChannel>(connection, channel);
            LogChannelOpened(Exchange.Name);
            var publisher = new PublisherConnection(open, _logger);
            return new Result<PublisherConnection, string>.Success(publisher);
        }
        catch (Exception ex) when (BrokerErrors.IsExpected(ex))
        {
            return new Result<PublisherConnection, string>.Failure($"Failed to connect to RabbitMQ: {ex.Message}");
        }
    }

    private static async Task<IChannel> OpenChannelAsync(IConnection connection, CancellationToken cancellationToken)
    {
        var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
        await channel.ExchangeDeclareAsync(
            exchange: Exchange.Name,
            type: ReferenceServiceExchange.Type,
            durable: ReferenceServiceExchange.Durable,
            autoDelete: ReferenceServiceExchange.AutoDelete,
            arguments: null,
            cancellationToken: cancellationToken);
        return channel;
    }
}
