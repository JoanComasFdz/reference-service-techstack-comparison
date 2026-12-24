namespace PerformanceTester.Orchestration.IntegrationTests.Infrastructure;

/// <summary>
/// Pure questions about the progress an <see cref="Orchestrator"/> reported, used as wait conditions and in assertions.
/// </summary>
public static class TestRunProgressQueries
{
    /// <summary>The phase reports, in order: which phase, and whether it started, completed or failed.</summary>
    public static IReadOnlyList<(TestPhase Phase, PhaseEvent Event)> ListPhaseEvents(IReadOnlyList<TestRunProgress> received) =>
        received
            .Select(progress => progress.Match<(TestPhase, PhaseEvent)?>(
                started => (started.Phase, PhaseEvent.Started),
                consumed => null,
                counted => null,
                completed => (completed.Phase, PhaseEvent.Completed),
                failed => (failed.Phase, PhaseEvent.Failed)))
            .OfType<(TestPhase, PhaseEvent)>()
            .ToList();

    /// <summary>Whether <paramref name="phase"/> was reported started.</summary>
    public static bool HasStarted(IReadOnlyList<TestRunProgress> received, TestPhase phase) =>
        ListPhaseEvents(received).Contains((phase, PhaseEvent.Started));

    /// <summary>Whether the API test reported at least one request made.</summary>
    public static bool HasCountedApiRequests(IReadOnlyList<TestRunProgress> received) =>
        received.Any(progress => progress.Match(
            started => false,
            consumed => false,
            counted => counted.Requests > 0,
            completed => false,
            failed => false));

    /// <summary>
    /// Whether <paramref name="expected"/> appears in the phase reports in this order, other reports allowed in
    /// between.
    /// </summary>
    public static bool HasReportedInOrder(IReadOnlyList<TestRunProgress> received, IReadOnlyList<(TestPhase Phase, PhaseEvent Event)> expected)
    {
        var events = ListPhaseEvents(received);
        var next = 0;
        foreach (var phaseEvent in events)
        {
            next += next < expected.Count && phaseEvent == expected[next] ? 1 : 0;
        }

        return next == expected.Count;
    }
}
