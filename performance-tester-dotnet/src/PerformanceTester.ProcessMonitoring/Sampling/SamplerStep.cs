using Dunet;

namespace PerformanceTester.ProcessMonitoring.Sampling;

/// <summary>
/// What <see cref="Sampler.Decide"/> returns: whether to keep sampling, and the actions to carry out now.
/// </summary>
[Union]
internal partial record SamplerStep
{
    /// <summary>Carry out <paramref name="Actions"/>, then continue in <paramref name="State"/>.</summary>
    partial record KeepSampling(SamplerState State, IReadOnlyList<SamplerAction> Actions);

    /// <summary>Carry out <paramref name="Actions"/>, then stop sampling.</summary>
    partial record StopSampling(IReadOnlyList<SamplerAction> Actions);
}
