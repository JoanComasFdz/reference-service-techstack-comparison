using Microsoft.Extensions.Logging;
using PerformanceTester.EventConsuming.Tracking;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Time;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace PerformanceTester.EventConsuming.RabbitMq;

/// <summary>
/// What RabbitMQ's callback counts on one connection: every event received, when the last one arrived, and the count
/// at which the tracking call in progress is woken. Written by RabbitMQ's dispatch thread, read by the tracking loop.
/// </summary>
internal sealed partial class Deliveries
{
    [LoggerMessage(Level = LogLevel.Debug, Message = "Could not acknowledge an event: the channel is closed")]
    private partial void LogAcknowledgementSkipped(Exception exception);

    private readonly ILogger _logger;
    private int _received;
    private long _lastEventTicks;
    private Option<TargetSignal> _target = new Option<TargetSignal>.None();

    public Deliveries(ILogger logger) => _logger = logger;

    /// <summary>Every event received on this connection so far.</summary>
    public int Received => Volatile.Read(ref _received);

    /// <summary>When the last event arrived, in UTC ticks of <see cref="RunClock"/>; 0 before the first.</summary>
    public long LastEventTicks => Interlocked.Read(ref _lastEventTicks);

    /// <summary>Wakes <paramref name="signal"/> once its count is reached; none stops waking any.</summary>
    public void Wake(Option<TargetSignal> signal) => Volatile.Write(ref _target, signal);

    /// <summary>RabbitMQ's callback: counts the event, then acknowledges it.</summary>
    public async Task OnMessageReceivedAsync(object sender, BasicDeliverEventArgs delivery)
    {
        var arrivedAt = RunClock.UtcNow.UtcTicks;
        Interlocked.Exchange(ref _lastEventTicks, arrivedAt);
        var received = Interlocked.Increment(ref _received);
        var target = Volatile.Read(ref _target);
        target.Tap(signal => signal.SignalWhenReached(received));
        // Acknowledge after counting: the event is processed.
        var consumer = (AsyncEventingBasicConsumer)sender;
        await AcknowledgeAsync(consumer.Channel, delivery.DeliveryTag);
    }

    private async Task AcknowledgeAsync(IChannel channel, ulong deliveryTag)
    {
        try
        {
            await channel.BasicAckAsync(deliveryTag, multiple: false);
        }
        catch (Exception ex) when (BrokerErrors.IsClosed(ex))
        {
            // The channel closed while disconnecting; the broker redelivers unacknowledged events to the next consumer.
            LogAcknowledgementSkipped(ex);
        }
    }
}
