using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// Value object representing a non-negative throughput rate (events per second).
/// </summary>
public sealed record EventsPerSecond : NonNegative<double, EventsPerSecond>
{
    private EventsPerSecond(double value) : base(value) { }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is negative.
    /// </summary>
    public static Result<EventsPerSecond, string> Parse(double value) =>
        Parse(value, "Events per second", v => new EventsPerSecond(v));
}
