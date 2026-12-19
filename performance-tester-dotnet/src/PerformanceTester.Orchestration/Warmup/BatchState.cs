namespace PerformanceTester.Orchestration.Warmup;

/// <summary>
/// How far one part of the warmup has got: the units done so far, each batch's rate (units per second), oldest
/// first, and the time its batches took.
/// </summary>
internal sealed record BatchState(int Done, IReadOnlyList<double> Rates, TimeSpan Elapsed)
{
    /// <summary>Nothing done yet.</summary>
    public static readonly BatchState Empty = new(0, [], TimeSpan.Zero);
}
