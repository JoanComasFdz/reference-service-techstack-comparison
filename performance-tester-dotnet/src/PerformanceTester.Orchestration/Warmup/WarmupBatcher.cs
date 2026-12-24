using PerformanceTester.Functional;
using PerformanceTester.Orchestration.Run;

namespace PerformanceTester.Orchestration.Warmup;

/// <summary>
/// Decides, batch by batch, how long one part of the warmup runs. Pure: the Orchestrator runs the batches and times
/// them.
/// </summary>
internal static class WarmupBatcher
{
    /// <summary>The first step of <paramref name="plan"/>: its first batch, or stop at once when its limit is zero.</summary>
    public static BatchStep Start(WarmupPlan plan) => DecideNext(plan, BatchState.Empty);

    /// <summary>
    /// The step after a batch of <paramref name="size"/> units ran from <paramref name="state"/> and took
    /// <paramref name="ran"/> (or failed): another batch while the limit isn't reached and, with
    /// <see cref="WarmupMode.UntilSteady"/>, the rate isn't steady; otherwise stop.
    /// </summary>
    public static BatchStep Decide(WarmupPlan plan, BatchState state, int size, Result<TimeSpan, string> ran) =>
        ran.Match(
            took => DecideAfterBatch(plan, state, size, took.Value),
            failed => Stop(failed.Error));

    private static BatchStep DecideAfterBatch(WarmupPlan plan, BatchState state, int size, TimeSpan took)
    {
        var batch = new WarmupBatch(size, took);
        IReadOnlyList<WarmupBatch> batches = [.. state.Batches, batch];
        var elapsed = state.Elapsed + took;
        var next = new BatchState(state.Done + size, batches, elapsed);
        return DecideNext(plan, next);
    }

    private static BatchStep DecideNext(WarmupPlan plan, BatchState state)
    {
        var steady = SteadyRate.IsSteady(state.Rates);
        var limitReached = state.Done >= plan.Limit;
        var steadyEnough = steady && plan.Mode is WarmupMode.UntilSteady;
        return limitReached || steadyEnough ? Stop(state, steady) : Continue(plan, state);
    }

    private static BatchStep Continue(WarmupPlan plan, BatchState state)
    {
        var size = Math.Min(plan.BatchSize, plan.Limit - state.Done);
        return new BatchStep.RunBatch(state, size);
    }

    private static BatchStep Stop(BatchState state, bool steady)
    {
        var amount = new WarmupAmount(state.Done, steady, state.Elapsed, state.Batches);
        var outcome = new Result<WarmupAmount, string>.Success(amount);
        return new BatchStep.Stopped(outcome);
    }

    private static BatchStep Stop(string error)
    {
        var outcome = new Result<WarmupAmount, string>.Failure(error);
        return new BatchStep.Stopped(outcome);
    }
}
