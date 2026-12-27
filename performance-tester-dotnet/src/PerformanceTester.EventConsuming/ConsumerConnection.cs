using System.Diagnostics;
using Microsoft.Extensions.Logging;
using PerformanceTester.EventConsuming.RabbitMq;
using PerformanceTester.EventConsuming.Tracking;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Messaging;
using PerformanceTester.Infrastructure.Time;
using PerformanceTester.Infrastructure.ValueObjects;
using RabbitMQ.Client;

namespace PerformanceTester.EventConsuming;

/// <summary>
/// An open connection that consumes the service's events, from <see cref="EventConsumer.ConnectAsync"/>: the queue is
/// bound and events are counted from the moment it exists. Track one batch at a time with
/// <see cref="TrackEventsAsync"/>; disposing it stops consuming and closes the connection.
/// </summary>
/// <remarks>
/// RabbitMQ's callback only counts each event and records when it arrived; while <see cref="TrackEventsAsync"/>
/// runs, a timer reads those every 500 ms and lets the pure <see cref="EventTracking.Decide"/> say whether to keep
/// waiting (and sample the throughput), succeed or time out.
/// </remarks>
public sealed partial class ConsumerConnection : IAsyncDisposable
{
    [LoggerMessage(Level = LogLevel.Information, Message = "=== Starting event tracking: expecting {EventCount} events, inactivity timeout: {TimeoutSeconds}s ===")]
    private partial void LogTrackingStarted(EventCount eventCount, double timeoutSeconds);

    [LoggerMessage(Level = LogLevel.Information, Message = "✓ Target count reached: {Received}/{EventCount} events")]
    private partial void LogTargetReached(int received, EventCount eventCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Disconnecting the consumer from RabbitMQ")]
    private partial void LogDisconnecting();

    [LoggerMessage(Level = LogLevel.Information, Message = "RabbitMQ consumer connection was already closed")]
    private partial void LogConnectionAlreadyClosed(Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Consumer disconnected from RabbitMQ")]
    private partial void LogDisconnected();

    private readonly ChannelConnection<IConnection, IChannel> _open;
    private readonly Deliveries _deliveries;
    private readonly ILogger _logger;

    internal ConsumerConnection(ChannelConnection<IConnection, IChannel> open, Deliveries deliveries, ILogger logger)
    {
        _open = open;
        _deliveries = deliveries;
        _logger = logger;
    }

    /// <summary>
    /// Waits until <paramref name="expectedCount"/> events have arrived, or until no event has arrived for
    /// <paramref name="inactivityTimeout"/>. The timeout counts from the last event, so a slow service that keeps making
    /// progress isn't cut off. Counts only events that arrive after the call starts. The call samples the throughput
    /// every 500 ms from its own start, so its first sample doesn't span an idle gap before it, and the samples'
    /// cumulative count starts from zero.
    /// </summary>
    /// <returns>
    /// Success with the call's throughput samples, oldest first, when the count is reached; a failure saying how many
    /// arrived when the timeout expired.
    /// </returns>
    /// <exception cref="OperationCanceledException">When <paramref name="cancellationToken"/> is cancelled.</exception>
    public async Task<Result<IReadOnlyList<EventThroughputSample>, string>> TrackEventsAsync(
        EventCount expectedCount,
        InactivityTimeout inactivityTimeout,
        Action<EventConsumerProgress> reportProgress,
        CancellationToken cancellationToken = default)
    {
        LogTrackingStarted(expectedCount, inactivityTimeout.Value.TotalSeconds);
        var startedAt = RunClock.UtcNow;
        var countAtStart = _deliveries.Received;
        // The callback wakes the loop at the target, so the call returns when the last event arrives, not at the next
        // tick: the event test's duration and the warmup's batch times are measured around this call.
        var signal = new TargetSignal(countAtStart + expectedCount.Value);
        var tracked = new Option<TargetSignal>.Some(signal);
        _deliveries.Wake(tracked);
        var started = new EventConsumerProgress.TrackingStarted(expectedCount, inactivityTimeout);
        reportProgress(started);
        try
        {
            var tracking = EventTracking.Start(expectedCount, inactivityTimeout.Value, startedAt);
            var decision = await TrackAsync(tracking, countAtStart, signal, reportProgress, cancellationToken);
            return decision.Match(
                waiting => throw new UnreachableException("Tracking only ends when reached or timed out"),
                reached => Complete(reached, reportProgress),
                timedOut => Fail(timedOut, reportProgress));
        }
        finally
        {
            var untracked = new Option<TargetSignal>.None();
            _deliveries.Wake(untracked);
        }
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
        var received = _deliveries.Received - countAtStart;
        var lastEventTicks = _deliveries.LastEventTicks;
        var lastEventAt = new DateTimeOffset(lastEventTicks, TimeSpan.Zero);
        var lastActivity = lastEventAt > startedAt ? lastEventAt : startedAt;
        var now = RunClock.UtcNow;
        return new Tick(now, received, lastActivity);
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

    private Result<IReadOnlyList<EventThroughputSample>, string> Complete(TrackingDecision.Reached reached, Action<EventConsumerProgress> reportProgress)
    {
        LogTargetReached(reached.Received, reached.Final.Expected);
        // A count of received events is never negative.
        var received = EventCount.Parse(reached.Received).OrThrow();
        var progress = new EventConsumerProgress.TargetReached(received);
        reportProgress(progress);
        return new Result<IReadOnlyList<EventThroughputSample>, string>.Success(reached.Final.Samples);
    }

    private Result<IReadOnlyList<EventThroughputSample>, string> Fail(TrackingDecision.TimedOut timedOut, Action<EventConsumerProgress> reportProgress)
    {
        // A count of received events is never negative.
        var received = EventCount.Parse(timedOut.Received).OrThrow();
        var progress = new EventConsumerProgress.TimedOut(received, timedOut.Final.Expected);
        reportProgress(progress);
        return new Result<IReadOnlyList<EventThroughputSample>, string>.Failure(timedOut.Reason);
    }

    /// <summary>
    /// Stops consuming and closes the channel and the connection. A connection the broker or the network already closed
    /// is logged and forgotten.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        LogDisconnecting();
        try
        {
            await _open.Channel.CloseAsync();
            await _open.Connection.CloseAsync();
        }
        catch (Exception ex) when (BrokerErrors.IsClosed(ex))
        {
            // The broker or the network closed it first: there is nothing left to close.
            LogConnectionAlreadyClosed(ex);
        }
        finally
        {
            await _open.DisposeAsync();
        }

        LogDisconnected();
    }
}
