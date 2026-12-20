using System.Diagnostics;

namespace PerformanceTester.Infrastructure.Time;

/// <summary>
/// The tester's one clock for measurements: the wall time read once, when the clock is first used, moved forward
/// by <see cref="Stopwatch"/>. Every timestamp a duration or a rate is computed from comes from here, so the
/// difference of two readings is always the time that passed, even when the system clock is stepped mid-run (an
/// NTP sync, a manual change). The readings stay close to the wall time, so they still label samples and reports.
/// </summary>
public static class RunClock
{
    private static readonly DateTimeOffset StartedAt = DateTimeOffset.UtcNow;
    private static readonly long StartedTimestamp = Stopwatch.GetTimestamp();

    /// <summary>
    /// The current time, in UTC. Never earlier than an earlier reading, and never jumps with the system clock.
    /// </summary>
    public static DateTimeOffset UtcNow => StartedAt + Stopwatch.GetElapsedTime(StartedTimestamp);
}
