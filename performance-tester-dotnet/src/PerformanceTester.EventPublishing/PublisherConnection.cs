using System.Text;
using Microsoft.Extensions.Logging;
using PerformanceTester.EventPublishing.Metrics;
using PerformanceTester.EventPublishing.RabbitMq;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Messaging;
using PerformanceTester.Infrastructure.Payloads;
using PerformanceTester.Infrastructure.Time;
using PerformanceTester.Infrastructure.ValueObjects;
using RabbitMQ.Client;

namespace PerformanceTester.EventPublishing;

/// <summary>
/// An open connection to RabbitMQ that publishes events to one exchange, from <see cref="EventPublisher.ConnectAsync"/>.
/// Publish as often as needed, one call at a time; disposing it closes the channel and the connection.
/// </summary>
public sealed class PublisherConnection : IAsyncDisposable
{
    private const int BatchSize = 100;
    private const int ProgressLogInterval = 1000;

    private readonly ChannelConnection<IConnection, IChannel> _open;
    private readonly CachedString _exchange;
    private readonly ILogger _logger;

    internal PublisherConnection(ChannelConnection<IConnection, IChannel> open, ExchangeName exchange, ILogger logger)
    {
        _open = open;
        // Encoded once instead of on every publish.
        _exchange = new CachedString(exchange.Value);
        _logger = logger;
    }

    /// <summary>
    /// Publishes <paramref name="count"/> events as persistent messages with <paramref name="message"/>'s routing key,
    /// each body rendered from its template: event <c>n</c> (from 0) gets <c>{{seq}}</c> <c>n</c>, a new GUID as
    /// <c>{{id}}</c> and the current time as <c>{{now}}</c>. So every call publishes the same sequence of bodies, apart
    /// from their IDs and times, and every service is measured with the same events. Publishes are pipelined: up to 100
    /// are in flight before the publisher waits for them.
    /// </summary>
    /// <param name="count">How many events to publish.</param>
    /// <param name="message">The routing key and body template of every event.</param>
    /// <param name="cancellationToken">Cancels publishing.</param>
    /// <returns>The metrics, or a failure when the connection closes while publishing.</returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public async Task<Result<PublishMetrics, string>> PublishEventsAsync(
        EventCount count,
        EventMessage message,
        CancellationToken cancellationToken = default)
    {
        _logger.LogPublishingStarted(count);
        var start = RunClock.UtcNow;
        try
        {
            await PublishAllAsync(count, message, cancellationToken);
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
    /// Closes the channel and the connection. A connection the broker or the network already closed is logged and
    /// forgotten.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        _logger.LogDisconnecting();
        try
        {
            await _open.Channel.CloseAsync();
            await _open.Connection.CloseAsync();
            _logger.LogConnectionClosed();
        }
        catch (Exception ex) when (BrokerErrors.IsExpected(ex))
        {
            // The broker or the network closed it first: there is nothing left to close.
            _logger.LogConnectionAlreadyClosed(ex);
        }
        finally
        {
            await _open.DisposeAsync();
        }
    }

    private async Task PublishAllAsync(EventCount count, EventMessage message, CancellationToken cancellationToken)
    {
        var routingKey = new CachedString(message.RoutingKey.Value);
        var properties = new BasicProperties
        {
            DeliveryMode = DeliveryModes.Persistent,
            ContentType = "application/json",
        };
        var inFlight = new List<ValueTask>(BatchSize);
        for (var published = 1; published <= count.Value; published++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var body = BuildEventBody(message.Body, published - 1);
            var publishing = _open.Channel.BasicPublishAsync(
                exchange: _exchange,
                routingKey: routingKey,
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
    /// The body of event <paramref name="sequence"/>, encoded. The event ID and the clock are read here, as labels of
    /// the event, not measurements: only its body carries them.
    /// </summary>
    private static ReadOnlyMemory<byte> BuildEventBody(PayloadTemplate template, int sequence)
    {
        var id = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var values = new PayloadValues(sequence, $"{id}", now);
        var body = template.Render(values);
        return Encoding.UTF8.GetBytes(body);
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
