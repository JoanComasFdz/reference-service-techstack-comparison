using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// Value object representing a non-negative count of events.
/// Base type for all event count variants (e.g. WarmupEventsCount).
/// </summary>
public record EventCount : NonNegative<int>
{
    /// <summary>Constructor for derived records.</summary>
    protected EventCount(int value) : base(value) { }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is negative.
    /// </summary>
    public static Result<EventCount, string> Parse(int value) =>
        Parse(value, "Event count", v => new EventCount(v));
}
