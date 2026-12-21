using PerformanceTester.ApiLoadTesting.K6;

namespace PerformanceTester.ApiLoadTesting.Reading;

/// <summary>
/// Decides what to do with each line of k6's output while it runs: keep the measurements the summary needs, count the
/// requests, and report progress at most every <see cref="ProgressInterval"/>.
/// </summary>
internal static class OutputReader
{
    /// <summary>The shortest time between two progress reports.</summary>
    public static readonly TimeSpan ProgressInterval = TimeSpan.FromMilliseconds(500);

    private static readonly IReadOnlyList<ReadingAction> NothingToKeep = [];

    /// <summary>
    /// The step for <paramref name="line"/>, read at <paramref name="now"/>.
    /// </summary>
    public static ReadingStep Decide(ReadingState state, string line, DateTimeOffset now)
    {
        var parsed = K6Output.ParseLine(line);
        var counted = parsed.Match(point => Count(state, point.Value), skipped => state);
        var kept = parsed.Match(point => Keep(point.Value), skipped => NothingToKeep);
        return now - counted.LastReport >= ProgressInterval
            ? Report(counted, kept, now)
            : new ReadingStep(counted, kept);
    }

    private static ReadingState Count(ReadingState state, K6Point point) => point.Match(
        requestMade => requestMade.Succeeded
            ? state with { Requests = state.Requests.Next() }
            : state with { Requests = state.Requests.Next(), Failed = state.Failed.Next() },
        requestTimed => state,
        virtualUsersSampled => state);

    private static IReadOnlyList<ReadingAction> Keep(K6Point point) => [new ReadingAction.KeepPoint(point)];

    private static ReadingStep Report(ReadingState state, IReadOnlyList<ReadingAction> kept, DateTimeOffset now)
    {
        var elapsed = now - state.StartedAt;
        var counted = new ApiLoadTesterProgress.RequestsCounted(elapsed, state.Duration, state.Requests, state.Failed);
        var report = new ReadingAction.Report(counted);
        var next = state with { LastReport = now };
        IReadOnlyList<ReadingAction> actions = [.. kept, report];
        return new ReadingStep(next, actions);
    }
}
