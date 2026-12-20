using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PerformanceTester.EventConsuming.RabbitMq;
using PerformanceTester.EventConsuming.Throughput;
using PerformanceTester.EventConsuming.Tracking;
using PerformanceTester.EventConsuming.ValueObjects;
using PerformanceTester.Functional;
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
/// A hosted service: it connects when the host starts (the queue is bound by the time <c>StartAsync</c> returns) and
/// disconnects when it stops. Every event received is counted into the throughput samples; while
/// <see cref="TrackEventsAsync"/> runs, events also count towards its target. One tracking call at a time.
/// </remarks>
public sealed class EventConsumer : BackgroundService
{
    /// <summary>The queue the consumer declares and reads, unless <c>AddEventConsuming</c> is given another.</summary>
    public const string DefaultQueueName = "performancetesterdotnet";

    /// <summary>The type of the events consumed, also their routing key.</summary>
    public const string EventType = Subscription.RoutingKey;

    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);

    private readonly RabbitMqConnectionString _connectionString;
    private readonly QueueName _queueName;
    private readonly ILogger<EventConsumer> _logger;

    // Events arrive on RabbitMQ's dispatch thread; tracking calls and checks run on the caller's. The gate makes each
    // read-decide-write of the window, its samples and the tracking call atomic; the decisions themselves are pure.
    private readonly Lock _gate = new();
    private readonly List<EventThroughputSample> _samples = [];
    private ThroughputWindow _window = ThroughputWindow.StartingAt(DateTimeOffset.UtcNow);
    private Option<ActiveTracking> _tracking = new Option<ActiveTracking>.None();

    private Option<ConsumerConnection> _connection = new Option<ConsumerConnection>.None();

    internal EventConsumer(RabbitMqConnectionString connectionString, QueueName queueName, ILogger<EventConsumer> logger)
    {
        _connectionString = connectionString;
        _queueName = queueName;
        _logger = logger;
    }

    /// <summary>
    /// Connects to RabbitMQ and starts consuming before the host reports started, so that events published right after
    /// the host starts aren't lost.
    /// </summary>
    /// <exception cref="BrokerUnreachableException">When RabbitMQ can't be reached.</exception>
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await ConnectAsync(cancellationToken);
        await base.StartAsync(cancellationToken);
    }

    /// <summary>
    /// Waits until <paramref name="expectedCount"/> events have arrived, or until no event has arrived for
    /// <paramref name="inactivityTimeout"/>. The timeout counts from the last event, so a slow service that keeps making
    /// progress isn't cut off. Counts only events that arrive after the call starts. The throughput window restarts
    /// with the call too, so its first sample measures from the call and not across an idle gap before it, and the
    /// samples' cumulative count starts again from zero.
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
        var now = DateTimeOffset.UtcNow;
        var session = TrackingSession.Start(expectedCount, inactivityTimeout, now);
        var outcome = new TaskCompletionSource<Result<Unit, string>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var active = new ActiveTracking(session, outcome, reportProgress);
        lock (_gate)
        {
            _window = ThroughputWindow.StartingAt(now);
            _tracking = new Option<ActiveTracking>.Some(active);
        }

        var started = new EventConsumerProgress.TrackingStarted(expectedCount, inactivityTimeout);
        reportProgress(started);
        Advance(current => current.OnStart(), OnCheckDecided);
        try
        {
            return await WaitForOutcomeAsync(outcome.Task, cancellationToken);
        }
        finally
        {
            lock (_gate)
            {
                _tracking = new Option<ActiveTracking>.None();
            }
        }
    }

    /// <summary>
    /// The throughput samples collected since the consumer started (or since <see cref="ClearSamples"/>), oldest
    /// first. Read them after the host stops, so the last partial window is included.
    /// </summary>
    public IReadOnlyCollection<EventThroughputSample> GetThroughputSamples()
    {
        lock (_gate)
        {
            return _samples.OrderBy(sample => sample.Timestamp).ToArray();
        }
    }

    /// <summary>
    /// Discards the samples collected so far, for example the warmup's before the measured test.
    /// </summary>
    public void ClearSamples()
    {
        lock (_gate)
        {
            _samples.Clear();
        }

        _logger.LogDebug("Throughput samples cleared");
    }

    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Consuming happens on RabbitMQ's callbacks; this only waits for the host to stop, then disconnects.
        var stopping = Task.Delay(Timeout.Infinite, stoppingToken);
        await stopping.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        await DisconnectAsync();
    }

    /// <summary>
    /// Waits for the tracking outcome, checking for inactivity every second.
    /// </summary>
    private async Task<Result<Unit, string>> WaitForOutcomeAsync(
        Task<Result<Unit, string>> outcome,
        CancellationToken cancellationToken)
    {
        while (!outcome.IsCompleted)
        {
            var checking = Task.Delay(CheckInterval, cancellationToken);
            await Task.WhenAny(outcome, checking);
            cancellationToken.ThrowIfCancellationRequested();
            var now = DateTimeOffset.UtcNow;
            Advance(session => session.OnCheck(now), OnCheckDecided);
        }

        return await outcome;
    }

    private async Task OnMessageReceivedAsync(object sender, BasicDeliverEventArgs delivery)
    {
        var now = DateTimeOffset.UtcNow;
        RecordThroughput(window => window.Record(now));
        Advance(session => session.OnEvent(now), OnEventDecided);
        // Acknowledge after counting: the event is processed.
        var consumer = (AsyncEventingBasicConsumer)sender;
        await AcknowledgeAsync(consumer.Channel, delivery.DeliveryTag);
    }

    /// <summary>
    /// Moves the throughput window on with <paramref name="step"/> and stores the sample it yields, if any, in place of
    /// the last one when it covers that one's window too.
    /// </summary>
    private void RecordThroughput(Func<ThroughputWindow, ThroughputStep> step)
    {
        lock (_gate)
        {
            var stepped = step(_window);
            _window = stepped.Window;
            stepped.Sample.Match(
                some => Store(some.Value, stepped.ReplacesLastSample),
                none => Unit.Value);
        }
    }

    // Called under the gate.
    private Unit Store(EventThroughputSample sample, bool replacesLastSample)
    {
        if (replacesLastSample && _samples.Count > 0)
        {
            _samples.RemoveAt(_samples.Count - 1);
        }

        _samples.Add(sample);
        return Unit.Value;
    }

    /// <summary>
    /// When a tracking call is in progress, lets <paramref name="decide"/> move its session on, keeps it while it is
    /// still waiting, and carries out the step with <paramref name="carryOut"/> outside the gate.
    /// </summary>
    private void Advance(Func<TrackingSession, TrackingStep> decide, Func<ActiveTracking, TrackingStep, Unit> carryOut)
    {
        Option<TrackingDecision> decided;
        lock (_gate)
        {
            decided = _tracking.Select(active =>
            {
                var step = decide(active.Session);
                return new TrackingDecision(active, step);
            });
            _tracking = from current in decided
                        from waiting in StillWaiting(current)
                        select waiting;
        }

        decided.Match(
            some => carryOut(some.Value.Active, some.Value.Step),
            none => Unit.Value);
    }

    private static Option<ActiveTracking> StillWaiting(TrackingDecision decided) =>
        decided.Step.Match<Option<ActiveTracking>>(
            waiting => new Option<ActiveTracking>.Some(decided.Active with { Session = waiting.Session }),
            reached => new Option<ActiveTracking>.None(),
            timedOut => new Option<ActiveTracking>.None());

    /// <summary>Carries out what the session decided after an event arrived.</summary>
    private Unit OnEventDecided(ActiveTracking active, TrackingStep step) =>
        step.Match(
            waiting => ReportReceived(active, waiting.Session),
            reached => ReceivedLast(active, reached.Session),
            timedOut => Fail(active, timedOut));

    /// <summary>Carries out what the session decided when no event arrived: at the start, or at a check.</summary>
    private Unit OnCheckDecided(ActiveTracking active, TrackingStep step) =>
        step.Match(
            waiting => Unit.Value,
            reached => Complete(active, reached.Session),
            timedOut => Fail(active, timedOut));

    private static Unit ReportReceived(ActiveTracking active, TrackingSession session)
    {
        // A count of received events is never negative.
        var received = EventCount.Parse(session.Received).OrThrow();
        var progress = new EventConsumerProgress.EventReceived(received, session.Expected);
        active.ReportProgress(progress);
        return Unit.Value;
    }

    private Unit ReceivedLast(ActiveTracking active, TrackingSession session)
    {
        ReportReceived(active, session);
        return Complete(active, session);
    }

    private Unit Complete(ActiveTracking active, TrackingSession session)
    {
        _logger.LogInformation("✓ Target count reached: {Current}/{Expected} events", session.Received, session.Expected);
        // A count of received events is never negative.
        var received = EventCount.Parse(session.Received).OrThrow();
        var reached = new EventConsumerProgress.TargetReached(received);
        active.ReportProgress(reached);
        // Sample the events of the last, partial window: a run shorter than 500 ms has no other sample.
        var now = DateTimeOffset.UtcNow;
        RecordThroughput(window => window.Flush(now));
        var success = new Result<Unit, string>.Success(Unit.Value);
        active.Outcome.TrySetResult(success);
        return Unit.Value;
    }

    private Unit Fail(ActiveTracking active, TrackingStep.TimedOut timedOut)
    {
        _logger.LogError("❌ {Reason}", timedOut.Reason);
        // A count of received events is never negative.
        var received = EventCount.Parse(timedOut.Session.Received).OrThrow();
        var progress = new EventConsumerProgress.TimedOut(received, timedOut.Session.Expected);
        active.ReportProgress(progress);
        var failure = new Result<Unit, string>.Failure(timedOut.Reason);
        active.Outcome.TrySetResult(failure);
        return Unit.Value;
    }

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

    private async Task ConnectAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("EventConsumer connecting to RabbitMQ at {ConnectionString}", _connectionString);
        var factory = new ConnectionFactory { Uri = _connectionString.ToUri() };
        var connection = await factory.CreateConnectionAsync(cancellationToken);
        var channel = await SubscribeOrCloseAsync(connection, cancellationToken);
        var opened = new ConsumerConnection(connection, channel);
        _connection = new Option<ConsumerConnection>.Some(opened);
        var now = DateTimeOffset.UtcNow;
        lock (_gate)
        {
            _window = ThroughputWindow.StartingAt(now);
        }

        _logger.LogInformation(
            "✓ Consuming queue '{Queue}', bound to '{Exchange}' with routing key '{RoutingKey}'",
            _queueName,
            Subscription.Exchange,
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
            exchange: Subscription.Exchange,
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
            exchange: Subscription.Exchange,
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

    private async Task DisconnectAsync()
    {
        var now = DateTimeOffset.UtcNow;
        RecordThroughput(window => window.Flush(now));
        var current = _connection;
        _connection = new Option<ConsumerConnection>.None();
        await current.Match(
            some => CloseAsync(some.Value),
            none => Task.CompletedTask);
    }

    private async Task CloseAsync(ConsumerConnection open)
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

        _logger.LogInformation("✓ EventConsumer disconnected: {Count} throughput samples", _samples.Count);
    }

    /// <summary>
    /// Whether <paramref name="exception"/> is how RabbitMQ.Client reports a channel or connection that is already
    /// closed, by the broker or the network.
    /// </summary>
    private static bool IsClosed(Exception exception) =>
        exception is OperationInterruptedException or AlreadyClosedException or IOException;
}
