using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.EventPublishing.Metrics;

/// <summary>
/// How fast events were published.
/// </summary>
internal static class Throughput
{
    /// <summary>
    /// The metrics for <paramref name="count"/> events published in <paramref name="elapsed"/>: events per second,
    /// or 0 when no time elapsed.
    /// </summary>
    public static PublishMetrics Measure(EventCount count, TimeSpan elapsed)
    {
        var rate = elapsed > TimeSpan.Zero ? count.Value / elapsed.TotalSeconds : 0.0;
        // A count is never negative and the elapsed time is positive here, so the rate isn't negative either.
        var eventsPerSecond = EventsPerSecond.Create(rate).OrThrow();
        return new PublishMetrics(count, elapsed, eventsPerSecond);
    }
}
