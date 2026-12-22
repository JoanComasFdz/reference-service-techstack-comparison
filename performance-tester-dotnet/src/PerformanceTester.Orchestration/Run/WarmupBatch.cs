namespace PerformanceTester.Orchestration.Run;

/// <summary>One batch of a warmup part: how many units (events or API calls) it ran and how long it took.</summary>
internal sealed record WarmupBatch(int Size, TimeSpan Took)
{
    /// <summary>The batch's rate, in units per second.</summary>
    public double Rate => Size / Math.Max(Took.TotalSeconds, double.Epsilon);
}
