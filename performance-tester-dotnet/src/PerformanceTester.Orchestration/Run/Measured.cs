namespace PerformanceTester.Orchestration.Run;

/// <summary>
/// What a measured phase's work produced, when its measured window started and ended (UTC), and the CPU time the
/// service used in it.
/// </summary>
/// <typeparam name="T">What the work produced: the publisher's metrics, or k6's result.</typeparam>
internal sealed record Measured<T>(T Output, DateTime Start, DateTime End, TimeSpan CpuTime);
