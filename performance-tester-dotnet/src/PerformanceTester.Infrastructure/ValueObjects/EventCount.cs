using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// Value object representing a non-negative count of events.
/// </summary>
public sealed record EventCount : NonNegative<int, EventCount>
{
    private EventCount(int value) : base(value) { }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is negative.
    /// </summary>
    public static Result<EventCount, string> Parse(int value) =>
        Parse(value, "Event count", v => new EventCount(v));
}
