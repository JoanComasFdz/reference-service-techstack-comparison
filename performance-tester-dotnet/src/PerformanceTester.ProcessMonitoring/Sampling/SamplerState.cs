using Dunet;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.ProcessMonitoring.ValueObjects;

namespace PerformanceTester.ProcessMonitoring.Sampling;

/// <summary>
/// The states the sampling loop acts on. Each state implies the effect the shell carries out next.
/// Stopping is not a state: <see cref="Sampler.Decide"/> returns <see cref="SamplerStep.StopSampling"/> instead.
/// </summary>
[Union]
internal partial record SamplerState
{
    /// <summary>No CPU reading yet. Effect: read the process immediately, to get the baseline.</summary>
    partial record Starting;

    /// <summary>
    /// Sampling. Effect: wait for the next tick, then read the process.
    /// </summary>
    /// <param name="PreviousCpu">The CPU reading the next sample is measured from.</param>
    /// <param name="Count">How many samples have been collected.</param>
    partial record Sampling(CpuSample PreviousCpu, SampleCount Count);
}
