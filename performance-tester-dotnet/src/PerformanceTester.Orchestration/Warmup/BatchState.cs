using PerformanceTester.Orchestration.Run;

namespace PerformanceTester.Orchestration.Warmup;

/// <summary>
/// How far one part of the warmup has got: the units done so far, each batch, oldest first, and the time its batches
/// took.
/// </summary>
internal sealed record BatchState(int Done, IReadOnlyList<WarmupBatch> Batches, TimeSpan Elapsed)
{
    /// <summary>Nothing done yet.</summary>
    public static readonly BatchState Empty = new(0, [], TimeSpan.Zero);

    /// <summary>Each batch's rate (units per second), oldest first.</summary>
    public IReadOnlyList<double> Rates => [.. Batches.Select(batch => batch.Rate)];
}
