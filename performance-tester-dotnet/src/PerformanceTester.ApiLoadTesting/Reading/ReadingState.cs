using PerformanceTester.ApiLoadTesting.ValueObjects;

namespace PerformanceTester.ApiLoadTesting.Reading;

/// <summary>
/// What <see cref="OutputReader.Decide"/> keeps between two lines of k6's output: when k6 started, when progress was
/// last reported, the requests counted so far, and the lines that couldn't be read.
/// </summary>
internal sealed record ReadingState(
    DateTimeOffset StartedAt,
    LoadDuration Duration,
    DateTimeOffset LastReport,
    RequestCount Requests,
    RequestCount Failed,
    LineCount Unreadable)
{
    /// <summary>Before the first line: nothing counted, and progress counts as reported when k6 started.</summary>
    public static ReadingState StartingAt(DateTimeOffset startedAt, LoadDuration duration) =>
        new(startedAt, duration, startedAt, RequestCount.Zero, RequestCount.Zero, LineCount.Zero);
}
