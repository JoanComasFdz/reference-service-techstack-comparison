namespace PerformanceTester.Orchestration.Run;

/// <summary>
/// When the warmup ran (UTC), and how many events, read API calls and write API calls it made.
/// </summary>
internal sealed record WarmupOutput(
    DateTime Start,
    DateTime End,
    WarmupAmount Events,
    WarmupAmount ApiCalls,
    WarmupAmount WriteApiCalls);
