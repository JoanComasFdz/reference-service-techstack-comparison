using PerformanceTester.Functional;

namespace PerformanceTester.EventConsuming.Throughput;

/// <summary>
/// The events received since the last throughput sample. A sample is due every 500 ms of events: the rate is the
/// events in the window divided by the window's length.
/// </summary>
/// <param name="StartedAt">When the window started: the last sample, or when consuming or the tracking call started.</param>
/// <param name="CountAtStart">The total event count when the window started.</param>
/// <param name="Total">Every event received since consuming or the tracking call started.</param>
internal sealed record ThroughputWindow(DateTimeOffset StartedAt, int CountAtStart, int Total)
{
    /// <summary>The shortest window a sample covers.</summary>
    public static TimeSpan SamplingInterval { get; } = TimeSpan.FromMilliseconds(500);

    /// <summary>A window with no events yet, starting at <paramref name="now"/>.</summary>
    public static ThroughputWindow StartingAt(DateTimeOffset now) => new(now, 0, 0);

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
            return counted.Close(now, elapsed);
        }

        var noSample = new Option<EventThroughputSample>.None();
        return new ThroughputStep(counted, noSample);
    }

    /// <summary>
    /// Closes the window at <paramref name="now"/> whatever its length, for the events not sampled yet: at the target
    /// count, and when consuming stops. Yields no sample when no event arrived since the last one.
    /// </summary>
    public ThroughputStep Flush(DateTimeOffset now)
    {
        if (Total == CountAtStart)
        {
            var noSample = new Option<EventThroughputSample>.None();
            return new ThroughputStep(this, noSample);
        }

        // A window that closes within the same tick still has a length, so the rate stays finite.
        var elapsed = now - StartedAt;
        var length = elapsed > TimeSpan.FromMilliseconds(1) ? elapsed : TimeSpan.FromMilliseconds(1);
        return Close(now, length);
    }

    private ThroughputStep Close(DateTimeOffset now, TimeSpan length)
    {
        var eventsInWindow = Total - CountAtStart;
        var eventsPerSecond = eventsInWindow / length.TotalSeconds;
        var sample = new EventThroughputSample(now, eventsPerSecond, Total);
        var next = new ThroughputWindow(now, Total, Total);
        var sampled = new Option<EventThroughputSample>.Some(sample);
        return new ThroughputStep(next, sampled);
    }
}
