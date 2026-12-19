namespace PerformanceTester.Orchestration.Warmup;

/// <summary>
/// How far one part of the warmup has got: the units done so far, and each batch's rate (units per second), oldest
/// first.
/// </summary>
internal sealed record BatchState(int Done, IReadOnlyList<double> Rates)
{
    /// <summary>Nothing done yet.</summary>
    public static readonly BatchState Empty = new(0, []);
}
