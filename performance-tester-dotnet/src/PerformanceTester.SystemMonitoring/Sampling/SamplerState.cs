using Dunet;
using PerformanceTester.Functional;
using PerformanceTester.SystemMonitoring.Reading;
using PerformanceTester.SystemMonitoring.ValueObjects;

namespace PerformanceTester.SystemMonitoring.Sampling;

/// <summary>
/// The states the sampling loop acts on. Each state implies the effect the shell carries out next.
/// Stopping is not a state: <see cref="Sampler.Decide"/> returns <see cref="SamplerStep.StopSampling"/> instead.
/// </summary>
[Union]
internal partial record SamplerState
{
    /// <summary>Nothing read yet. Effect: read the system immediately, to get the baseline.</summary>
    partial record Starting;

    /// <summary>Effect: wait for the next tick, then read the system.</summary>
    /// <param name="PreviousCpu">The counters the next CPU percentage is measured from; none on Windows.</param>
    /// <param name="Count">Samples collected so far.</param>
    /// <param name="StartedAt">When the baseline was read; samples report the seconds since.</param>
    partial record Sampling(Option<CpuCounters> PreviousCpu, SampleCount Count, DateTimeOffset StartedAt);

    /// <summary>
    /// The host is stopping. Effect: read the system immediately, with a fresh timeout, for one of the last
    /// <paramref name="Remaining"/> samples, so the series ends at the same time as the other monitors'.
    /// </summary>
    partial record Finishing(Option<CpuCounters> PreviousCpu, SampleCount Count, DateTimeOffset StartedAt, int Remaining);
}
