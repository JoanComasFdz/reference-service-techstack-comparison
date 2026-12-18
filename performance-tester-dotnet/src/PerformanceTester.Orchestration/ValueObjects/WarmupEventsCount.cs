using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Orchestration.ValueObjects;

/// <summary>
/// Event count specifically for warmup phase. Inherits from <see cref="EventCount"/>
/// so it can be passed directly wherever <see cref="EventCount"/> is expected.
/// </summary>
public sealed record WarmupEventsCount : EventCount
{
    private WarmupEventsCount(int value) : base(value) { }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is negative. Hides <see cref="EventCount.Parse(int)"/>, so
    /// <c>WarmupEventsCount.Parse</c> returns a warmup count.
    /// </summary>
    public static new Result<WarmupEventsCount, string> Parse(int value) =>
        Parse(value, "Warmup event count", v => new WarmupEventsCount(v));
}
