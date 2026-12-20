namespace PerformanceTester.EventConsuming.Throughput;

/// <summary>The span of events a throughput sample measured.</summary>
/// <param name="StartedAt">When the sampled window started.</param>
/// <param name="CountAtStart">The total event count when the sampled window started.</param>
internal sealed record SampledWindow(DateTimeOffset StartedAt, int CountAtStart);
