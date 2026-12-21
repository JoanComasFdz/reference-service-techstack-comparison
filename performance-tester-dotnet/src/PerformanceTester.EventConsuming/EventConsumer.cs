using System.Collections.Immutable;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using PerformanceTester.EventConsuming.RabbitMq;
using PerformanceTester.EventConsuming.Tracking;
using PerformanceTester.EventConsuming.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Messaging;
using PerformanceTester.Infrastructure.Time;
using PerformanceTester.Infrastructure.ValueObjects;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitMQ.Client.Exceptions;

namespace PerformanceTester.EventConsuming;

/// <summary>
/// Consumes the events the service under test publishes after processing each one, counts them, and measures their
/// throughput.
/// </summary>
/// <remarks>
/// The caller connects it (the queue is bound by the time <see cref="ConnectAsync"/> returns) and disconnects it; it
/// can connect again after. RabbitMQ's callback only counts each event and records when it arrived; while
/// <see cref="TrackEventsAsync"/> runs, a timer reads those every 500 ms and lets the pure
/// <see cref="EventTracking.Decide"/> say whether to keep waiting (and sample the throughput), succeed or time out.
/// One tracking call at a time, and one caller connects and disconnects it.
/// </remarks>
public sealed class EventConsumer
{
    /// <summary>The queue the consumer declares and reads, unless <c>AddEventConsuming</c> is given another.</summary>
    public const string DefaultQueueName = "performancetesterdotnet";

    /// <summary>The type of the events consumed, also their routing key.</summary>
    public const string EventType = Subscription.RoutingKey;

    private readonly RabbitMqConnectionString _connectionString;
    private readonly QueueName _queueName;
    private readonly ILogger<EventConsumer> _logger;

    // Written by RabbitMQ's dispatch thread, read by the tracking loop: the count of every event received, the UTC
    // ticks of the last one, and the count at which the tracking call in progress is woken.
    private int _received;
    private long _lastEventTicks;
    private Option<TargetSignal> _target = new Option<TargetSignal>.None();

    // Replaced whole, never changed in place: each tracking call adds its samples when it ends.
    private ImmutableList<EventThroughputSample> _samples = [];

    private Option<ChannelConnection<IConnection, IChannel>> _connection = new Option<ChannelConnection<IConnection, IChannel>>.None();

    internal EventConsumer(RabbitMqConnectionString connectionString, QueueName queueName, ILogger<EventConsumer> logger)
    {
        _connectionString = connectionString;
        _queueName = queueName;
        _logger = logger;
    }

    /// <summary>
    /// Connects to RabbitMQ, declares and binds the queue, and starts consuming: events published after this returns
    /// are counted. Does nothing when already connected.
    /// </summary>
    /// <returns>A failure when RabbitMQ can't be reached or closes the connection.</returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public async Task<Result<Unit, string>> ConnectAsync(CancellationToken cancellationToken = default)
    {
        if (_connection is Option<ChannelConnection<IConnection, IChannel>>.Some)
        {
            _logger.LogWarning("EventConsumer already connected to RabbitMQ");
            return new Result<Unit, string>.Success(Unit.Value);
        }

        try
        {
            await OpenAsync(cancellationToken);
        }
        catch (BrokerUnreachableException ex)
        {
            _logger.LogError(ex, "EventConsumer can't reach RabbitMQ");
            return new Result<Unit, string>.Failure($"RabbitMQ can't be reached: {ex.Message}");
        }
        catch (Exception ex) when (IsClosed(ex))
        {
            _logger.LogError(ex, "RabbitMQ closed the EventConsumer's connection while it subscribed");
            return new Result<Unit, string>.Failure($"RabbitMQ closed the connection: {ex.Message}");
        }

        return new Result<Unit, string>.Success(Unit.Value);
    }

    /// <summary>
    /// Stops consuming and closes the channel and the connection. Safe to call when not connected, and more than once.
    /// A connection the broker or the network already closed is logged and forgotten. The counts and the samples stay.
    /// </summary>
    public async Task DisconnectAsync()
    {
        var current = _connection;
        _connection = new Option<ChannelConnection<IConnection, IChannel>>.None();
        await current.Match(
            some => CloseAsync(some.Value),
            none => Task.CompletedTask);
    }

    /// <summary>
    /// Waits until <paramref name="expectedCount"/> events have arrived, or until no event has arrived for
    /// <paramref name="inactivityTimeout"/>. The timeout counts from the last event, so a slow service that keeps making
    /// progress isn't cut off. Counts only events that arrive after the call starts. The call samples the throughput
    /// every 500 ms from its own start, so its first sample doesn't span an idle gap before it, and the samples'
    /// cumulative count starts from zero. The samples are added to <see cref="GetThroughputSamples"/> when it ends.
    /// </summary>
    /// <returns>Success when the count is reached; a failure saying how many arrived when the timeout expired.</returns>
    /// <exception cref="ArgumentOutOfRangeException">When <paramref name="inactivityTimeout"/> is negative.</exception>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public async Task<Result<Unit, string>> TrackEventsAsync(
        EventCount expectedCount,
        TimeSpan inactivityTimeout,
        Action<EventConsumerProgress> reportProgress,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(inactivityTimeout, TimeSpan.Zero);
        _logger.LogInformation(
            "=== Starting event tracking: expecting {Count} events, inactivity timeout: {Timeout}s ===",
            expectedCount,
            inactivityTimeout.TotalSeconds);
        var startedAt = RunClock.UtcNow;
        var countAtStart = Volatile.Read(ref _received);
        // The callback wakes the loop at the target, so the call returns when the last event arrives, not at the next
        // tick: the event test's duration and the warmup's batch times are measured around this call.
        var signal = new TargetSignal(countAtStart + expectedCount.Value);
        var tracked = new Option<TargetSignal>.Some(signal);
        Volatile.Write(ref _target, tracked);
        var started = new EventConsumerProgress.TrackingStarted(expectedCount, inactivityTimeout);
        reportProgress(started);
        try
        {
            var tracking = EventTracking.Start(expectedCount, inactivityTimeout, startedAt);
            var decision = await TrackAsync(tracking, countAtStart, signal, reportProgress, cancellationToken);
            return decision.Match(
                waiting => throw new UnreachableException("Tracking only ends when reached or timed out"),
                reached => Complete(reached, reportProgress),
                timedOut => Fail(timedOut, reportProgress));
        }
        finally
        {
            var untracked = new Option<TargetSignal>.None();
            Volatile.Write(ref _target, untracked);
        }
    }

    /// <summary>
    /// The throughput samples of the tracking calls that ended since the consumer was created (or since
    /// <see cref="ClearSamples"/>), oldest first.
    /// </summary>
    public IReadOnlyCollection<EventThroughputSample> GetThroughputSamples() => Volatile.Read(ref _samples);

    /// <summary>
    /// Discards the samples collected so far, for example the warmup's before the measured test.
    /// </summary>
    public void ClearSamples()
    {
        Volatile.Write(ref _samples, []);
        _logger.LogDebug("Throughput samples cleared");
    }

    /// <summary>
    /// Decides at once, then at every tick of a 500 ms timer or when the callback signals the target, until the
    /// decision is no longer to wait. Reports the events received when the count changed.
    /// </summary>
    private async Task<TrackingDecision> TrackAsync(
        EventTracking tracking,
        int countAtStart,
        TargetSignal signal,
        Action<EventConsumerProgress> reportProgress,
        CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(EventTracking.SamplingInterval);
        var tick = timer.WaitForNextTickAsync(cancellationToken).AsTask();
        var reported = 0;
        var first = ReadTick(tracking.StartedAt, countAtStart);
        var decision = tracking.Decide(first);
        while (decision is TrackingDecision.Waiting waiting)
        {
            reported = ReportReceived(waiting.Received, reported, tracking.Expected, reportProgress);
            await Task.WhenAny(tick, signal.Reached);
            cancellationToken.ThrowIfCancellationRequested();
            tick = tick.IsCompleted ? timer.WaitForNextTickAsync(cancellationToken).AsTask() : tick;
            var next = ReadTick(tracking.StartedAt, countAtStart);
            decision = waiting.Next.Decide(next);
        }

        var received = decision.Match(waiting => waiting.Received, reached => reached.Received, timedOut => timedOut.Received);
        ReportReceived(received, reported, tracking.Expected, reportProgress);
        return decision;
    }

    /// <summary>What the callback counted since the call started at <paramref name="startedAt"/>, read now.</summary>
    private Tick ReadTick(DateTimeOffset startedAt, int countAtStart)
    {
        // The callback writes the time before the count, so reading the count first means the time read after it is
        // never older than the last event counted: an event that just arrived can't look like a timeout.
        var received = Volatile.Read(ref _received) - countAtStart;
        var lastEventTicks = Interlocked.Read(ref _lastEventTicks);
        var lastEventAt = new DateTimeOffset(lastEventTicks, TimeSpan.Zero);
        var lastActivity = lastEventAt > startedAt ? lastEventAt : startedAt;
        var now = RunClock.UtcNow;
        return new Tick(now, received, lastActivity);
    }

    private async Task OnMessageReceivedAsync(object sender, BasicDeliverEventArgs delivery)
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

    /// <summary>Reports <paramref name="received"/> when it grew since <paramref name="reported"/>; returns what was reported last.</summary>
    private static int ReportReceived(int received, int reported, EventCount expected, Action<EventConsumerProgress> reportProgress)
    {
        if (received <= reported)
        {
            return reported;
        }

        // A count of received events is never negative.
        var count = EventCount.Parse(received).OrThrow();
        var progress = new EventConsumerProgress.EventReceived(count, expected);
        reportProgress(progress);
        return received;
    }

    private Result<Unit, string> Complete(TrackingDecision.Reached reached, Action<EventConsumerProgress> reportProgress)
    {
        _logger.LogInformation("✓ Target count reached: {Current}/{Expected} events", reached.Received, reached.Final.Expected);
        // A count of received events is never negative.
        var received = EventCount.Parse(reached.Received).OrThrow();
        var progress = new EventConsumerProgress.TargetReached(received);
        reportProgress(progress);
        AddSamples(reached.Final.Samples);
        return new Result<Unit, string>.Success(Unit.Value);
    }

    private Result<Unit, string> Fail(TrackingDecision.TimedOut timedOut, Action<EventConsumerProgress> reportProgress)
    {
        _logger.LogError("❌ {Reason}", timedOut.Reason);
        // A count of received events is never negative.
        var received = EventCount.Parse(timedOut.Received).OrThrow();
        var progress = new EventConsumerProgress.TimedOut(received, timedOut.Final.Expected);
        reportProgress(progress);
        AddSamples(timedOut.Final.Samples);
        return new Result<Unit, string>.Failure(timedOut.Reason);
    }

    private void AddSamples(ImmutableList<EventThroughputSample> samples) =>
        ImmutableInterlocked.Update(ref _samples, current => current.AddRange(samples));

    private async Task AcknowledgeAsync(IChannel channel, ulong deliveryTag)
    {
        try
        {
            await channel.BasicAckAsync(deliveryTag, multiple: false);
        }
        catch (Exception ex) when (IsClosed(ex))
        {
            // The channel closed while disconnecting; the broker redelivers unacknowledged events to the next consumer.
            _logger.LogDebug(ex, "Could not acknowledge an event: the channel is closed");
        }
    }

    private async Task OpenAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("EventConsumer connecting to RabbitMQ at {ConnectionString}", _connectionString);
        var factory = new ConnectionFactory { Uri = _connectionString.ToUri() };
        var connection = await factory.CreateConnectionAsync(cancellationToken);
        var channel = await SubscribeOrCloseAsync(connection, cancellationToken);
        var opened = new ChannelConnection<IConnection, IChannel>(connection, channel);
        _connection = new Option<ChannelConnection<IConnection, IChannel>>.Some(opened);
        _logger.LogInformation(
            "✓ Consuming queue '{Queue}', bound to '{Exchange}' with routing key '{RoutingKey}'",
            _queueName,
            ReferenceServiceExchange.Name,
            Subscription.RoutingKey);
    }

    /// <summary>
    /// Opens the channel on <paramref name="connection"/> and starts consuming. If that fails or is cancelled, closes
    /// the connection before the error propagates, so a half-open connection is never left behind.
    /// </summary>
    private async Task<IChannel> SubscribeOrCloseAsync(IConnection connection, CancellationToken cancellationToken)
    {
        var subscribing = SubscribeAsync(connection, cancellationToken);
        await ((Task)subscribing).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (!subscribing.IsCompletedSuccessfully)
        {
            // Disposing the connection closes it, and any channel on it.
            await connection.DisposeAsync();
        }

        return await subscribing;
    }

    private async Task<IChannel> SubscribeAsync(IConnection connection, CancellationToken cancellationToken)
    {
        var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
        await channel.ExchangeDeclareAsync(
            exchange: ReferenceServiceExchange.Name,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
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
            exchange: ReferenceServiceExchange.Name,
            routingKey: Subscription.RoutingKey,
            arguments: null,
            cancellationToken: cancellationToken);
        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: Subscription.PrefetchCount,
            global: false,
            cancellationToken: cancellationToken);
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += OnMessageReceivedAsync;
        await channel.BasicConsumeAsync(
            queue: _queueName.Value,
            autoAck: false,
            consumer: consumer,
            cancellationToken: cancellationToken);
        return channel;
    }

    private async Task CloseAsync(ChannelConnection<IConnection, IChannel> open)
    {
        _logger.LogInformation("EventConsumer disconnecting from RabbitMQ...");
        try
        {
            await open.Channel.CloseAsync();
            await open.Connection.CloseAsync();
        }
        catch (Exception ex) when (IsClosed(ex))
        {
            // The broker or the network closed it first: there is nothing left to close.
            _logger.LogWarning(ex, "RabbitMQ connection was already closed");
        }
        finally
        {
            await open.DisposeAsync();
        }

        var samples = Volatile.Read(ref _samples);
        _logger.LogInformation("✓ EventConsumer disconnected: {Count} throughput samples", samples.Count);
    }

    /// <summary>
    /// Whether <paramref name="exception"/> is how RabbitMQ.Client reports a channel or connection that is already
    /// closed, by the broker or the network.
    /// </summary>
    private static bool IsClosed(Exception exception) =>
        exception is OperationInterruptedException or AlreadyClosedException or IOException;
}
