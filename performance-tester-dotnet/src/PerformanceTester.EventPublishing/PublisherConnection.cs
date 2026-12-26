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
/// An open connection to RabbitMQ that publishes events, from <see cref="EventPublisher.ConnectAsync"/>. Publish as
/// often as needed, one call at a time; disposing it closes the channel and the connection.
/// </summary>
public sealed partial class PublisherConnection : IAsyncDisposable
{
    [LoggerMessage(Level = LogLevel.Information, Message = "=== Publishing {EventCount} events ===")]
    private partial void LogPublishingStarted(EventCount eventCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Published {EventCount} events in {DurationSeconds:F2}s ({EventsPerSecond:F2} events/sec)")]
    private partial void LogEventsPublished(EventCount eventCount, double durationSeconds, double eventsPerSecond);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Published {Published}/{EventCount} events")]
    private partial void LogPublishingProgressed(int published, EventCount eventCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Disconnecting from RabbitMQ")]
    private partial void LogDisconnecting();

    [LoggerMessage(Level = LogLevel.Information, Message = "RabbitMQ connection closed")]
    private partial void LogConnectionClosed();

    [LoggerMessage(Level = LogLevel.Warning, Message = "RabbitMQ connection was already closed")]
    private partial void LogConnectionAlreadyClosed(Exception exception);

    private const int BatchSize = 100;
    private const int ProgressLogInterval = 1000;

    /// <summary>
    /// The seed of the devices and status changes: every call publishes the same sequence, so every service is
    /// measured with the same events (only their IDs and times differ).
    /// </summary>
    private const int EventContentSeed = 20_261_220;

    private readonly ChannelConnection<IConnection, IChannel> _open;
    private readonly ILogger _logger;

    internal PublisherConnection(ChannelConnection<IConnection, IChannel> open, ILogger logger)
    {
        _open = open;
        _logger = logger;
    }

    /// <summary>
    /// Publishes <paramref name="count"/> events, each for a device and status change picked at random from a fixed
    /// seed, as persistent messages: every call publishes the same devices and status changes, in the same order.
    /// Publishes are pipelined: up to 100 are in flight before the publisher waits for them.
    /// </summary>
    /// <returns>The metrics, or a failure when the connection closes while publishing.</returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public async Task<Result<PublishMetrics, string>> PublishEventsAsync(
        EventCount count,
        CancellationToken cancellationToken = default)
    {
        LogPublishingStarted(count);
        var start = RunClock.UtcNow;
        try
        {
            await PublishAllAsync(count, cancellationToken);
        }
        catch (Exception ex) when (BrokerErrors.IsExpected(ex))
        {
            return new Result<PublishMetrics, string>.Failure($"Failed to publish events: {ex.Message}");
        }

        var duration = RunClock.UtcNow - start;
        var metrics = Throughput.Measure(count, duration);
        LogEventsPublished(metrics.EventCount, metrics.Duration.TotalSeconds, metrics.EventsPerSecond.Value);
        return new Result<PublishMetrics, string>.Success(metrics);
    }

    /// <summary>
    /// Closes the channel and the connection. A connection the broker or the network already closed is logged and
    /// forgotten.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        LogDisconnecting();
        try
        {
            await _open.Channel.CloseAsync();
            await _open.Connection.CloseAsync();
            LogConnectionClosed();
        }
        catch (Exception ex) when (BrokerErrors.IsExpected(ex))
        {
            // The broker or the network closed it first: there is nothing left to close.
            LogConnectionAlreadyClosed(ex);
        }
        finally
        {
            await _open.DisposeAsync();
        }
    }

    private async Task PublishAllAsync(EventCount count, CancellationToken cancellationToken)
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
            var publishing = _open.Channel.BasicPublishAsync(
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
                LogPublishingProgressed(published, count);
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
}
