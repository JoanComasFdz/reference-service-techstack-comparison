using PerformanceTester.EventConsuming;
using PerformanceTester.EventPublishing;

namespace PerformanceTester.Orchestration.Events;

/// <summary>
/// What publishing the event test's events while the service consumed them produced: the publisher's metrics and the
/// consumer's throughput samples, oldest first.
/// </summary>
internal sealed record ConsumedEvents(PublishMetrics Published, IReadOnlyList<EventThroughputSample> ThroughputSamples);
