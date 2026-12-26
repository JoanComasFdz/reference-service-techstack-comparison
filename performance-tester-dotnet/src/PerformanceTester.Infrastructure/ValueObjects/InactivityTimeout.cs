using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Time;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// How long the event consumer waits for the next event before tracking fails. Typed as
/// <c>&lt;number&gt;&lt;unit&gt;</c> (<see cref="DurationText"/>), so never negative.
/// </summary>
public sealed record InactivityTimeout
{
    private InactivityTimeout(TimeSpan value) => Value = value;

    /// <summary>The timeout.</summary>
    public TimeSpan Value { get; }

    /// <summary>
    /// Parses <paramref name="duration"/> as typed (<c>30s</c>, <c>2m</c>). Fails when <see cref="DurationText.Parse"/>
    /// does.
    /// </summary>
    public static Result<InactivityTimeout, string> Parse(string duration) =>
        from time in DurationText.Parse(duration, "inactivity timeout")
        select new InactivityTimeout(time);

    /// <inheritdoc/>
    public override string ToString() => Value.ToString();
}
