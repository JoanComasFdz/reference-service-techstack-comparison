using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.EventPublishing;

/// <summary>
/// How a call to <see cref="PublisherConnection.PublishEventsAsync"/> went.
/// </summary>
/// <param name="EventCount">Number of events published.</param>
/// <param name="Duration">Time taken to publish all of them.</param>
/// <param name="EventsPerSecond">Throughput: <paramref name="EventCount"/> divided by <paramref name="Duration"/>.</param>
public sealed record PublishMetrics(
    EventCount EventCount,
    TimeSpan Duration,
    EventsPerSecond EventsPerSecond);
