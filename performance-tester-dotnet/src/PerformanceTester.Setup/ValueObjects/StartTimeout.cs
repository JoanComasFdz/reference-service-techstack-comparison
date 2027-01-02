using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Time;

namespace PerformanceTester.Setup.ValueObjects;

/// <summary>
/// How long a launched service has to become ready: to print its ready line, and to listen on its port. Typed as
/// <c>&lt;number&gt;&lt;unit&gt;</c> (<see cref="DurationText"/>); never zero.
/// </summary>
public sealed record StartTimeout
{
    private StartTimeout(TimeSpan value) => Value = value;

    /// <summary>The timeout.</summary>
    public TimeSpan Value { get; }

    /// <summary>Parses <paramref name="duration"/> as typed (<c>60s</c>, <c>2m</c>). Fails when it isn't a duration or is zero.</summary>
    public static Result<StartTimeout, string> Parse(string duration) =>
        from time in DurationText.Parse(duration, "start timeout")
        from positive in RequirePositive(time, duration)
        select positive;

    private static Result<StartTimeout, string> RequirePositive(TimeSpan time, string duration)
    {
        if (time <= TimeSpan.Zero)
        {
            return new Result<StartTimeout, string>.Failure($"Invalid start timeout: '{duration}' is too short");
        }

        var timeout = new StartTimeout(time);
        return new Result<StartTimeout, string>.Success(timeout);
    }

    /// <inheritdoc/>
    public override string ToString() => DurationText.Format(Value);
}
