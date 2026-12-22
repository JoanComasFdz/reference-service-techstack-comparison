namespace PerformanceTester.Reporting;

/// <summary>
/// One batch of a warmup part, as the warmup timed it.
/// </summary>
public sealed record WarmupBatchResult
{
    /// <summary>
    /// Events or API calls the batch ran.
    /// </summary>
    public required int Units { get; init; }

    /// <summary>
    /// How long the batch took, in seconds.
    /// </summary>
    public required double Seconds { get; init; }
}
