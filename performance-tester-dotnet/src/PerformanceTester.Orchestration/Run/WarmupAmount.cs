namespace PerformanceTester.Orchestration.Run;

/// <summary>
/// How much one part of the warmup (events, read API calls or write API calls) did, whether its rate was steady when it
/// stopped (false when it reached its limit first, or ran too few batches to tell), how long its batches took, and
/// each batch, oldest first.
/// </summary>
internal sealed record WarmupAmount(int Count, bool Steady, TimeSpan Duration, IReadOnlyList<WarmupBatch> Batches);
