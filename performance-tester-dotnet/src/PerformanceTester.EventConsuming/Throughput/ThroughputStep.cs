using PerformanceTester.Functional;

namespace PerformanceTester.EventConsuming.Throughput;

/// <summary>
/// What a <see cref="ThroughputWindow"/> operation returns: the window to keep, and the sample to store, if one is due.
/// </summary>
internal sealed record ThroughputStep(ThroughputWindow Window, Option<EventThroughputSample> Sample);
