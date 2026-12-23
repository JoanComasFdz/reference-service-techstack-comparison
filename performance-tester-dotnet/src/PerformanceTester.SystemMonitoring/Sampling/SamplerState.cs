using Dunet;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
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
    /// <param name="FailedInARow">The reads that failed since the last one that worked.</param>
    partial record Starting(FailedReads FailedInARow);

    /// <summary>Effect: wait for the next tick, then read the system.</summary>
    /// <param name="PreviousCpu">The counters the next CPU percentage is measured from; none on Windows.</param>
    /// <param name="Count">Samples collected so far.</param>
    /// <param name="FailedInARow">The reads that failed since the last one that worked.</param>
    partial record Sampling(Option<CpuCounters> PreviousCpu, SampleCount Count, FailedReads FailedInARow);
}
