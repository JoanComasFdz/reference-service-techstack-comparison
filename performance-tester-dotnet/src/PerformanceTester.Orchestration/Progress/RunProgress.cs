using PerformanceTester.ApiLoadTesting;
using PerformanceTester.EventConsuming;
using PerformanceTester.Functional;

namespace PerformanceTester.Orchestration.Progress;

/// <summary>
/// Turns the slices' progress into the run's: the events consumed (at most every <see cref="EventInterval"/>), the
/// event test completing when the last event arrives, and the API requests counted.
/// </summary>
internal static class RunProgress
{
    /// <summary>The shortest time between two reports of the events consumed.</summary>
    public static readonly TimeSpan EventInterval = TimeSpan.FromMilliseconds(200);

    private static readonly Option<TestRunProgress> Nothing = new Option<TestRunProgress>.None();

    /// <summary>
    /// What to report for <paramref name="progress"/>, received at <paramref name="now"/>, when progress was last
    /// reported at <paramref name="lastReport"/>.
    /// </summary>
    public static EventProgressStep FromEvents(DateTimeOffset lastReport, DateTimeOffset now, EventConsumerProgress progress) =>
        progress.Match(
            trackingStarted => new EventProgressStep(lastReport, Nothing),
            eventReceived => now - lastReport >= EventInterval ? DecideConsumed(now, eventReceived) : new EventProgressStep(lastReport, Nothing),
            targetReached => DecideLastEventConsumed(lastReport),
            timedOut => new EventProgressStep(lastReport, Nothing));

    /// <summary>
    /// What to report for the API load tester's <paramref name="progress"/>: only the requests counted.
    /// </summary>
    public static Option<TestRunProgress> FromApi(ApiLoadTesterProgress progress) =>
        progress.Match(
            testStarted => Nothing,
            requestsCounted => ToRequestsCounted(requestsCounted),
            testFinished => Nothing);

    private static EventProgressStep DecideConsumed(DateTimeOffset now, EventConsumerProgress.EventReceived received)
    {
        var consumed = new TestRunProgress.EventsConsumed(received.Received, received.Expected);
        var report = new Option<TestRunProgress>.Some(consumed);
        return new EventProgressStep(now, report);
    }

    private static EventProgressStep DecideLastEventConsumed(DateTimeOffset lastReport)
    {
        var completed = new TestRunProgress.PhaseCompleted(TestPhase.EventTest, "Complete");
        var report = new Option<TestRunProgress>.Some(completed);
        return new EventProgressStep(lastReport, report);
    }

    private static Option<TestRunProgress> ToRequestsCounted(ApiLoadTesterProgress.RequestsCounted counted)
    {
        var requests = new TestRunProgress.ApiRequestsCounted(counted.Elapsed, counted.Duration.Value, counted.Requests.Value);
        return new Option<TestRunProgress>.Some(requests);
    }
}
