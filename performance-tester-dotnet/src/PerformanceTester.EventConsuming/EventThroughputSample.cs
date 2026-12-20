using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.EventConsuming;

/// <summary>
/// Represents an event throughput measurement sample at a specific point in time.
/// This model is owned by the EventConsuming slice (producer-owned contract).
/// </summary>
/// <param name="Timestamp">When this sample was captured (UTC).</param>
/// <param name="ThroughputEventsPerSecond">Events processed per second at this sample time.</param>
/// <param name="CumulativeEventCount">Total events processed since the tracking call that took the sample started.</param>
public sealed record EventThroughputSample(
    DateTimeOffset Timestamp,
    EventsPerSecond ThroughputEventsPerSecond,
    EventCount CumulativeEventCount);
