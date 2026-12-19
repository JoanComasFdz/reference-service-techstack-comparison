using Dunet;
using PerformanceTester.Functional;
using PerformanceTester.Orchestration.Run;

namespace PerformanceTester.Orchestration.Warmup;

/// <summary>
/// What <see cref="WarmupBatcher"/> decides: run another batch, or stop with how much ran (or the failure that ended it).
/// </summary>
[Union]
internal partial record BatchStep
{
    /// <summary>Run a batch of <paramref name="Size"/> units, then decide again from <paramref name="State"/>.</summary>
    partial record RunBatch(BatchState State, int Size);

    /// <summary>Stop: how much ran and whether its rate was steady, or why a batch failed.</summary>
    partial record Stopped(Result<WarmupAmount, string> Outcome);
}
