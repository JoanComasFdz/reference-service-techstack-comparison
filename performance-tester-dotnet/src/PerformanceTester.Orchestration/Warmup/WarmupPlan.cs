namespace PerformanceTester.Orchestration.Warmup;

/// <summary>
/// One part of the warmup (events, read API calls or write API calls): at most <paramref name="Limit"/> units, in
/// batches of <paramref name="BatchSize"/>, stopping sooner once the rate is steady unless <paramref name="Mode"/> is
/// <see cref="WarmupMode.Fixed"/>.
/// </summary>
internal sealed record WarmupPlan(int Limit, int BatchSize, WarmupMode Mode);
