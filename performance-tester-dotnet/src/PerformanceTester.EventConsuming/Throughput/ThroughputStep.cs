using PerformanceTester.Functional;

namespace PerformanceTester.EventConsuming.Throughput;

/// <summary>
/// What a <see cref="ThroughputWindow"/> operation returns: the window to keep, and the sample to store, if one is due.
/// </summary>
/// <param name="Window">The window to keep.</param>
/// <param name="Sample">The sample to store, if one is due.</param>
/// <param name="ReplacesLastSample">Whether <paramref name="Sample"/> covers the last stored sample's window too and takes its place.</param>
internal sealed record ThroughputStep(ThroughputWindow Window, Option<EventThroughputSample> Sample, bool ReplacesLastSample = false);
