using PerformanceTester.ApiLoadTesting.K6;
using PerformanceTester.Functional;

namespace PerformanceTester.ApiLoadTesting.Reading;

/// <summary>
/// Decides what to do with each line of k6's output while it runs: keep the measurements the summary needs, count the
/// requests, count and log the lines that couldn't be read, and report progress at most every
/// <see cref="ProgressInterval"/>.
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
        var counted = parsed.Match(point => Count(state, point.Value), skipped => CountUnreadable(state, skipped.Error));
        var kept = parsed.Match(point => Keep(point.Value), skipped => FlagUnreadable(skipped.Error));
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

    private static ReadingState CountUnreadable(ReadingState state, ParseLineError error)
    {
        var unreadable = FindUnreadableLine(error);
        return unreadable.Match(some => state with { Unreadable = state.Unreadable.Next() }, none => state);
    }

    private static IReadOnlyList<ReadingAction> FlagUnreadable(ParseLineError error)
    {
        var unreadable = FindUnreadableLine(error);
        return unreadable.Match<IReadOnlyList<ReadingAction>>(some => [new ReadingAction.LogUnreadable(some.Value)], none => NothingToKeep);
    }

    /// <summary>
    /// The line when <paramref name="error"/> says it was meant to be read but couldn't be: it isn't JSON, or it is a
    /// point without a time or a number. k6 writes nothing else to its output, so such a line is a measurement lost,
    /// perhaps a request. None for the lines skipped on purpose.
    /// </summary>
    private static Option<string> FindUnreadableLine(ParseLineError error) => error.Match<Option<string>>(
        emptyLine => new Option<string>.None(),
        invalidJson => invalidJson.Line,
        notAPoint => new Option<string>.None(),
        irrelevantMetric => new Option<string>.None(),
        malformedPoint => malformedPoint.Line);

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
