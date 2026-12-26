using Microsoft.Extensions.Logging;
using PerformanceTester.EventPublishing.CloudEvents;
using PerformanceTester.EventPublishing.Metrics;
using PerformanceTester.EventPublishing.RabbitMq;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Messaging;
using PerformanceTester.Infrastructure.Time;
using PerformanceTester.Infrastructure.ValueObjects;
using RabbitMQ.Client;

namespace PerformanceTester.EventPublishing;

/// <summary>
/// Publishes <c>instrument.status.changed</c> CloudEvents to RabbitMQ as fast as the broker accepts them.
/// </summary>
/// <remarks>
/// Call <see cref="ConnectAsync"/> once, then <see cref="PublishEventsAsync"/> as often as needed, then
/// <see cref="DisconnectAsync"/>. The connection and its channel are kept between calls.
/// </remarks>
public sealed class EventPublisher
{
    /// <summary>The CloudEvents <c>type</c> of the events published, also their routing key.</summary>
    public const string EventType = InstrumentStatusChangedEvent.Type;

    private const int BatchSize = 100;
    private const int ProgressLogInterval = 1000;

    /// <summary>
    /// The seed of the devices and status changes: every call publishes the same sequence, so every service is
    /// measured with the same events (only their IDs and times differ).
    /// </summary>
    private const int EventContentSeed = 20_261_220;

    private readonly RabbitMqConnectionString _connectionString;
    private readonly ILogger<EventPublisher> _logger;
    private readonly SemaphoreSlim _connectionLock = new(1, 1);
    private Option<ChannelConnection<IConnection, IChannel>> _connection = new Option<ChannelConnection<IConnection, IChannel>>.None();

    internal EventPublisher(RabbitMqConnectionString connectionString, ILogger<EventPublisher> logger)
    {
        _connectionString = connectionString;
        _logger = logger;
    }

    /// <summary>
    /// Connects to RabbitMQ, opens the publishing channel and declares the exchange. Does nothing when already
    /// connected.
    /// </summary>
    /// <returns>A failure when the broker can't be reached, refuses the credentials, or closes the connection.</returns>
    public async Task<Result<Unit, string>> ConnectAsync(CancellationToken cancellationToken = default)
    {
        await _connectionLock.WaitAsync(cancellationToken);
        try
        {
            return await _connection.Match(
                some => KeepConnection(),
                none => OpenAsync(cancellationToken));
        }
        finally
        {
            _connectionLock.Release();
        }
    }

    /// <summary>
    /// Publishes <paramref name="count"/> events, each for a device and status change picked at random from a fixed
    /// seed, as persistent messages: every call publishes the same devices and status changes, in the same order. Publishes are pipelined: up to 100 are in flight before the publisher waits for them.
    /// </summary>
    /// <returns>The metrics, or a failure when the connection closes while publishing.</returns>
    /// <exception cref="InvalidOperationException">When <see cref="ConnectAsync"/> hasn't succeeded first.</exception>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public async Task<Result<PublishMetrics, string>> PublishEventsAsync(
        EventCount count,
        CancellationToken cancellationToken = default)
    {
        var channel = RequireChannel();
        _logger.LogPublishingStarted(count);
        var start = RunClock.UtcNow;
        try
        {
            await PublishAllAsync(channel, count, cancellationToken);
        }
        catch (Exception ex) when (BrokerErrors.IsExpected(ex))
        {
            return new Result<PublishMetrics, string>.Failure($"Failed to publish events: {ex.Message}");
        }

        var duration = RunClock.UtcNow - start;
        var metrics = Throughput.Measure(count, duration);
        _logger.LogEventsPublished(metrics.EventCount, metrics.Duration.TotalSeconds, metrics.EventsPerSecond.Value);
        return new Result<PublishMetrics, string>.Success(metrics);
    }

    /// <summary>
    /// Closes the channel and the connection. Safe to call when not connected, and more than once. A connection
    /// the broker or the network already closed is logged and forgotten.
    /// </summary>
    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        await _connectionLock.WaitAsync(cancellationToken);
        try
        {
            var current = _connection;
            _connection = new Option<ChannelConnection<IConnection, IChannel>>.None();
            await current.Match(
                some => CloseAsync(some.Value, cancellationToken),
                none =>
                {
                    _logger.LogNothingToDisconnect();
                    return Task.CompletedTask;
                });
        }
        finally
        {
            _connectionLock.Release();
        }
    }

    private Task<Result<Unit, string>> KeepConnection()
    {
        _logger.LogAlreadyConnected();
        var connected = new Result<Unit, string>.Success(Unit.Value);
        return Task.FromResult<Result<Unit, string>>(connected);
    }

    private async Task<Result<Unit, string>> OpenAsync(CancellationToken cancellationToken)
    {
        _logger.LogConnecting(_connectionString);
        var factory = new ConnectionFactory { Uri = _connectionString.ToUri() };
        try
        {
            var connection = await factory.CreateConnectionAsync(cancellationToken);
            var channel = await ChannelOpening.OpenOrCloseAsync(connection, OpenChannelAsync, cancellationToken);
            var opened = new ChannelConnection<IConnection, IChannel>(connection, channel);
            _connection = new Option<ChannelConnection<IConnection, IChannel>>.Some(opened);
        }
        catch (Exception ex) when (BrokerErrors.IsExpected(ex))
        {
            return new Result<Unit, string>.Failure($"Failed to connect to RabbitMQ: {ex.Message}");
        }

        _logger.LogChannelOpened(Exchange.Name);
        return new Result<Unit, string>.Success(Unit.Value);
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

    private IChannel RequireChannel() =>
        _connection.Match(
            some => some.Value.Channel,
            none => throw new InvalidOperationException("Not connected to RabbitMQ. Call ConnectAsync() before publishing."));

    private async Task PublishAllAsync(IChannel channel, EventCount count, CancellationToken cancellationToken)
    {
        var properties = new BasicProperties
        {
            DeliveryMode = DeliveryModes.Persistent,
            ContentType = "application/json",
        };
        var inFlight = new List<ValueTask>(BatchSize);
        var random = new Random(EventContentSeed);
        for (var published = 1; published <= count.Value; published++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var body = BuildEventBody(random);
            var publishing = channel.BasicPublishAsync(
                exchange: Exchange.CachedName,
                routingKey: Exchange.CachedRoutingKey,
                mandatory: false,
                basicProperties: properties,
                body: body,
                cancellationToken: cancellationToken);
            inFlight.Add(publishing);
            if (inFlight.Count == BatchSize)
            {
                await CompleteAllAsync(inFlight);
            }

            if (published % ProgressLogInterval == 0)
            {
                _logger.LogPublishingProgressed(published, count);
            }
        }

        await CompleteAllAsync(inFlight);
    }

    /// <summary>
    /// A new event for the next device and status change <paramref name="random"/> picks, serialized. The event ID
    /// and the clock are read here; <see cref="InstrumentStatusChangedEvent.Create"/> builds the event from them.
    /// </summary>
    private static ReadOnlyMemory<byte> BuildEventBody(Random random)
    {
        var deviceIndex = random.Next(StatusChanges.DeviceCount);
        var deviceId = StatusChanges.FormatDeviceId(deviceIndex);
        var transitionIndex = random.Next(StatusChanges.Transitions.Count);
        var transition = StatusChanges.Transitions[transitionIndex];
        var id = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var cloudEvent = InstrumentStatusChangedEvent.Create(deviceId, transition, id, now);
        return InstrumentStatusChangedEvent.Serialize(cloudEvent);
    }

    private static async Task CompleteAllAsync(List<ValueTask> inFlight)
    {
        foreach (var publishing in inFlight)
        {
            await publishing;
        }

        inFlight.Clear();
    }

    private async Task CloseAsync(ChannelConnection<IConnection, IChannel> open, CancellationToken cancellationToken)
    {
        _logger.LogDisconnecting();
        try
        {
            await open.Channel.CloseAsync(cancellationToken);
            await open.Connection.CloseAsync(cancellationToken);
            _logger.LogConnectionClosed();
        }
        catch (Exception ex) when (BrokerErrors.IsExpected(ex))
        {
            // The broker or the network closed it first: there is nothing left to close.
            _logger.LogConnectionAlreadyClosed(ex);
        }
        finally
        {
            await open.DisposeAsync();
        }
    }
}
