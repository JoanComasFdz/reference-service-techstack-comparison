using System.Collections.Immutable;
using System.Globalization;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.EventConsuming.Tracking;

/// <summary>
/// One call to <see cref="ConsumerConnection.TrackEventsAsync"/>: how many events it waits for, how long it waits for the
/// next one, and the throughput samples taken so far. <see cref="Decide"/> moves it on at each tick.
/// </summary>
/// <remarks>
/// <para>
/// The timeout is an <em>inactivity</em> timeout: it counts from the last event, not from the start, so a slow service
/// that keeps making progress isn't cut off.
/// </para>
/// <para>
/// A throughput window starts at the last sample (or at the start) and is sampled at the first tick at least
/// <see cref="SamplingInterval"/> after it started that has new events: the rate is the events in the window divided by
/// its length. Windows without events keep growing, so the samples cover the call without gaps or overlaps.
/// </para>
/// </remarks>
/// <param name="Expected">The events to wait for.</param>
/// <param name="InactivityTimeout">The longest wait for the next event.</param>
/// <param name="StartedAt">When the call started: where the first window starts.</param>
/// <param name="Samples">The throughput samples taken so far, oldest first.</param>
internal sealed record EventTracking(
    EventCount Expected,
    TimeSpan InactivityTimeout,
    DateTimeOffset StartedAt,
    ImmutableList<EventThroughputSample> Samples)
{
    /// <summary>The time between two ticks, and the shortest window a sample covers.</summary>
    public static TimeSpan SamplingInterval { get; } = TimeSpan.FromMilliseconds(500);

    /// <summary>The length a window that closes within the same tick counts as, so the rate stays finite.</summary>
    private static readonly TimeSpan ShortestLength = TimeSpan.FromMilliseconds(1);

    /// <summary>A call that starts at <paramref name="now"/>, with no samples.</summary>
    public static EventTracking Start(EventCount expected, TimeSpan inactivityTimeout, DateTimeOffset now) =>
        new(expected, inactivityTimeout, now, []);

    /// <summary>
    /// What to do at <paramref name="tick"/>: the target is reached (the last window is sampled), the call timed out
    /// because no event arrived for longer than <see cref="InactivityTimeout"/>, or it keeps waiting (sampling the
    /// window when one is due). Reached wins over a timeout.
    /// </summary>
    public TrackingDecision Decide(Tick tick)
    {
        if (tick.Received >= Expected.Value)
        {
            var final = Flush(tick.Now, tick.Received);
            return new TrackingDecision.Reached(final, tick.Received);
        }

        var quiet = tick.Now - tick.LastEventAt;
        if (quiet > InactivityTimeout)
        {
            var reason = DescribeTimeout(tick.Received);
            return new TrackingDecision.TimedOut(this, tick.Received, reason);
        }

        var next = RecordSample(tick.Now, tick.Received);
        return new TrackingDecision.Waiting(next, tick.Received);
    }

    /// <summary>The failure message for an inactivity timeout, as Orchestration reports it.</summary>
    public string DescribeTimeout(int received) => string.Create(
        CultureInfo.InvariantCulture,
        $"Inactivity timeout expired: No events received for {InactivityTimeout.TotalSeconds}s (received {received}/{Expected})");

    /// <summary>Samples the current window when it has lasted <see cref="SamplingInterval"/> and has new events.</summary>
    private EventTracking RecordSample(DateTimeOffset now, int received)
    {
        var window = FindWindowEndingSample(Samples.Count);
        var length = now - window.StartedAt;
        if (received == window.CountAtStart || length < SamplingInterval)
        {
            return this;
        }

        var sample = window.Close(now, received, length);
        return this with { Samples = Samples.Add(sample) };
    }

    /// <summary>
    /// Samples the last, partial window at the target, so even a call shorter than <see cref="SamplingInterval"/> has a
    /// sample. Nothing to sample when no event arrived since the last sample.
    /// </summary>
    /// <remarks>
    /// A window shorter than <see cref="SamplingInterval"/> joins the last sample's window: one sample over both
    /// replaces it. Alone, a short window's rate depends on how the last events were batched (50 events delivered
    /// within 1 ms read as 50,000 events/s) and would set the peak. Without an earlier sample, the short window is
    /// sampled on its own.
    /// </remarks>
    private EventTracking Flush(DateTimeOffset now, int received)
    {
        var window = FindWindowEndingSample(Samples.Count);
        if (received == window.CountAtStart)
        {
            return this;
        }

        var length = now - window.StartedAt;
        if (length >= SamplingInterval)
        {
            var sample = window.Close(now, received, length);
            return this with { Samples = Samples.Add(sample) };
        }

        if (Samples.IsEmpty)
        {
            var atLeastShortest = length > ShortestLength ? length : ShortestLength;
            var only = window.Close(now, received, atLeastShortest);
            return this with { Samples = [only] };
        }

        var lastIndex = Samples.Count - 1;
        var joined = FindWindowEndingSample(lastIndex);
        var merged = joined.Close(now, received, now - joined.StartedAt);
        return this with { Samples = Samples.SetItem(lastIndex, merged) };
    }

    /// <summary>
    /// The window that the sample at <paramref name="index"/> covers, or will cover: it starts where the sample before
    /// it ends, or at the start.
    /// </summary>
    private Window FindWindowEndingSample(int index)
    {
        if (index == 0)
        {
            return new Window(StartedAt, 0);
        }

        var previous = Samples[index - 1];
        return new Window(previous.Timestamp, previous.CumulativeEventCount.Value);
    }

    private sealed record Window(DateTimeOffset StartedAt, int CountAtStart)
    {
        public EventThroughputSample Close(DateTimeOffset now, int received, TimeSpan length)
        {
            var eventsInWindow = received - CountAtStart;
            var eventsPerSecond = eventsInWindow / length.TotalSeconds;
            // Counts only grow, and a window's length is positive: neither can be negative.
            var rate = EventsPerSecond.Parse(eventsPerSecond).OrThrow();
            var total = EventCount.Parse(received).OrThrow();
            return new EventThroughputSample(now, rate, total);
        }
    }
}
