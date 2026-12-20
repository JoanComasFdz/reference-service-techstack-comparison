using System.Diagnostics;
using Microsoft.Extensions.Logging;
using PerformanceTester.EventPublishing.CloudEvents;
using PerformanceTester.EventPublishing.Metrics;
using PerformanceTester.EventPublishing.RabbitMq;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Messaging;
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
                some => AlreadyConnected(),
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
        _logger.LogInformation("=== Publishing {Count} events ===", count);
        var stopwatch = Stopwatch.StartNew();
        try
        {
            await PublishAllAsync(channel, count, cancellationToken);
        }
        catch (Exception ex) when (BrokerErrors.IsExpected(ex))
        {
            _logger.LogError(ex, "Failed to publish events after {Duration:F2}s", stopwatch.Elapsed.TotalSeconds);
            return new Result<PublishMetrics, string>.Failure($"Failed to publish events: {ex.Message}");
        }

        var metrics = Throughput.Measure(count, stopwatch.Elapsed);
        _logger.LogInformation(
            "Published {Count} events in {Duration:F2}s ({Throughput:F2} events/sec)",
            metrics.EventCount,
            metrics.Duration.TotalSeconds,
            metrics.EventsPerSecond.Value);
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
                none => LogNotConnected());
        }
        finally
        {
            _connectionLock.Release();
        }
    }

    private Task<Result<Unit, string>> AlreadyConnected()
    {
        _logger.LogWarning("Already connected to RabbitMQ");
        var connected = new Result<Unit, string>.Success(Unit.Value);
        return Task.FromResult<Result<Unit, string>>(connected);
    }

    private async Task<Result<Unit, string>> OpenAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Connecting to RabbitMQ at {ConnectionString}", _connectionString);
        var factory = new ConnectionFactory { Uri = _connectionString.ToUri() };
        try
        {
            var connection = await factory.CreateConnectionAsync(cancellationToken);
            var channel = await OpenChannelOrCloseAsync(connection, cancellationToken);
            var opened = new ChannelConnection<IConnection, IChannel>(connection, channel);
            _connection = new Option<ChannelConnection<IConnection, IChannel>>.Some(opened);
        }
        catch (Exception ex) when (BrokerErrors.IsExpected(ex))
        {
            _logger.LogError(ex, "Failed to connect to RabbitMQ");
            return new Result<Unit, string>.Failure($"Failed to connect to RabbitMQ: {ex.Message}");
        }

        _logger.LogInformation("RabbitMQ publisher channel created and exchange '{Exchange}' declared", Exchange.Name);
        return new Result<Unit, string>.Success(Unit.Value);
    }

    /// <summary>
    /// Opens the channel on <paramref name="connection"/>. If that fails or is cancelled, closes the connection
    /// before the error propagates, so a half-open connection is never left behind.
    /// </summary>
    private static async Task<IChannel> OpenChannelOrCloseAsync(IConnection connection, CancellationToken cancellationToken)
    {
        var opening = OpenChannelAsync(connection, cancellationToken);
        await ((Task)opening).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (!opening.IsCompletedSuccessfully)
        {
            // Disposing the connection closes it, and any channel on it.
            await connection.DisposeAsync();
        }

        return await opening;
    }

    private static async Task<IChannel> OpenChannelAsync(IConnection connection, CancellationToken cancellationToken)
    {
        var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
        await channel.ExchangeDeclareAsync(
            exchange: Exchange.Name,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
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
            var body = NextEventBody(random);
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
                _logger.LogDebug("Published {Current}/{Total} events", published, count);
            }
        }

        await CompleteAllAsync(inFlight);
    }

    /// <summary>
    /// A new event for the next device and status change <paramref name="random"/> picks, serialized. The event ID
    /// and the clock are read here; <see cref="InstrumentStatusChangedEvent.Create"/> builds the event from them.
    /// </summary>
    private static ReadOnlyMemory<byte> NextEventBody(Random random)
    {
        var deviceIndex = random.Next(StatusChanges.DeviceCount);
        var deviceId = StatusChanges.DeviceId(deviceIndex);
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
        _logger.LogInformation("Disconnecting from RabbitMQ");
        try
        {
            await open.Channel.CloseAsync(cancellationToken);
            await open.Connection.CloseAsync(cancellationToken);
            _logger.LogInformation("RabbitMQ connection closed");
        }
        catch (Exception ex) when (BrokerErrors.IsExpected(ex))
        {
            // The broker or the network closed it first: there is nothing left to close.
            _logger.LogWarning(ex, "RabbitMQ connection was already closed");
        }
        finally
        {
            await open.DisposeAsync();
        }
    }

    private Task LogNotConnected()
    {
        _logger.LogDebug("Not connected, nothing to disconnect");
        return Task.CompletedTask;
    }
}
