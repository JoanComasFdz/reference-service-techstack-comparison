namespace PerformanceTester.EventConsuming.IntegrationTests.Infrastructure;

/// <summary>
/// Pure questions about the progress an <see cref="EventConsumer"/> reported, used as wait conditions and in
/// assertions.
/// </summary>
public static class EventConsumerProgressQueries
{
    /// <summary>The highest received count reported; 0 when no event was reported.</summary>
    public static int CountReceived(IReadOnlyList<EventConsumerProgress> received) =>
        received
            .OfType<EventConsumerProgress.EventReceived>()
            .Select(progress => progress.Received.Value)
            .DefaultIfEmpty(0)
            .Max();

    /// <summary>Whether progress of type <typeparamref name="TProgress"/> was reported.</summary>
    public static bool HasReported<TProgress>(IReadOnlyList<EventConsumerProgress> received)
        where TProgress : EventConsumerProgress =>
        received.OfType<TProgress>().Any();

    /// <summary>
    /// Whether <typeparamref name="TFirst"/> was reported, and <typeparamref name="TThen"/> after it.
    /// </summary>
    public static bool HasReportedInOrder<TFirst, TThen>(IReadOnlyList<EventConsumerProgress> received)
        where TFirst : EventConsumerProgress
        where TThen : EventConsumerProgress
    {
        var first = received.ToList().FindIndex(progress => progress is TFirst);
        var then = received.ToList().FindLastIndex(progress => progress is TThen);
        return first >= 0 && then > first;
    }
}
