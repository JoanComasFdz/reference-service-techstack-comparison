using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.EventConsuming.Throughput;

/// <summary>
/// The events received since the last throughput sample. A sample is due every 500 ms of events: the rate is the
/// events in the window divided by the window's length. Each window starts where the previous sample ends, so the
/// samples cover the tracking call without gaps or overlaps.
/// </summary>
/// <param name="StartedAt">When the window started: the last sample, or when consuming or the tracking call started.</param>
/// <param name="CountAtStart">The total event count when the window started.</param>
/// <param name="Total">Every event received since consuming or the tracking call started.</param>
/// <param name="LastSampled">The window of the last sample, which a short final window joins when flushed.</param>
internal sealed record ThroughputWindow(
    DateTimeOffset StartedAt,
    int CountAtStart,
    int Total,
    Option<SampledWindow> LastSampled)
{
    /// <summary>The shortest window a sample covers.</summary>
    public static TimeSpan SamplingInterval { get; } = TimeSpan.FromMilliseconds(500);

    /// <summary>The length a window that closes within the same tick counts as, so the rate stays finite.</summary>
    private static readonly TimeSpan ShortestLength = TimeSpan.FromMilliseconds(1);

    /// <summary>A window with no events and no sample yet, starting at <paramref name="now"/>.</summary>
    public static ThroughputWindow StartingAt(DateTimeOffset now)
    {
        var noSample = new Option<SampledWindow>.None();
        return new ThroughputWindow(now, 0, 0, noSample);
    }

    /// <summary>
    /// One more event, received at <paramref name="now"/>. When the window has lasted
    /// <see cref="SamplingInterval"/> or more, it yields a sample and a new window starts.
    /// </summary>
    public ThroughputStep Record(DateTimeOffset now)
    {
        var counted = this with { Total = Total + 1 };
        var elapsed = now - StartedAt;
        if (elapsed >= SamplingInterval)
        {
            var window = new SampledWindow(StartedAt, CountAtStart);
            return counted.Close(window, now, elapsed, replacesLastSample: false);
        }

        var noSample = new Option<EventThroughputSample>.None();
        return new ThroughputStep(counted, noSample);
    }

    /// <summary>
    /// Closes the window at <paramref name="now"/>, for the events not sampled yet: at the target count, and when
    /// consuming stops. Yields no sample when no event arrived since the last one.
    /// </summary>
    /// <remarks>
    /// A window shorter than <see cref="SamplingInterval"/> joins the last sample's window: the sample it yields covers
    /// both and replaces the last one. Alone, a short window's rate depends on how the last events were batched (50
    /// events delivered within 1 ms read as 50,000 events/s) and would set the peak. Without an earlier sample (a run
    /// shorter than 500 ms), the short window is sampled on its own.
    /// </remarks>
    public ThroughputStep Flush(DateTimeOffset now)
    {
        if (Total == CountAtStart)
        {
            var noSample = new Option<EventThroughputSample>.None();
            return new ThroughputStep(this, noSample);
        }

        var elapsed = now - StartedAt;
        var current = new SampledWindow(StartedAt, CountAtStart);
        if (elapsed >= SamplingInterval)
        {
            return Close(current, now, elapsed, replacesLastSample: false);
        }

        return LastSampled.Match(
            last => Close(last.Value, now, now - last.Value.StartedAt, replacesLastSample: true),
            none => Close(current, now, elapsed > ShortestLength ? elapsed : ShortestLength, replacesLastSample: false));
    }

    private ThroughputStep Close(SampledWindow window, DateTimeOffset now, TimeSpan length, bool replacesLastSample)
    {
        var eventsInWindow = Total - window.CountAtStart;
        var eventsPerSecond = eventsInWindow / length.TotalSeconds;
        // Counts only grow, and the window's length is positive: neither can be negative.
        var rate = EventsPerSecond.Parse(eventsPerSecond).OrThrow();
        var cumulative = EventCount.Parse(Total).OrThrow();
        var sample = new EventThroughputSample(now, rate, cumulative);
        var sampled = new Option<SampledWindow>.Some(window);
        var next = new ThroughputWindow(now, Total, Total, sampled);
        var stored = new Option<EventThroughputSample>.Some(sample);
        return new ThroughputStep(next, stored, replacesLastSample);
    }
}
