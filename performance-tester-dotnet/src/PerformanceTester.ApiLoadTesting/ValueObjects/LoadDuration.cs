using PerformanceTester.Functional;

namespace PerformanceTester.ApiLoadTesting.ValueObjects;

/// <summary>
/// How long k6 sends requests. At least one millisecond, the smallest unit k6 takes.
/// </summary>
public sealed record LoadDuration
{
    private LoadDuration(TimeSpan value) => Value = value;

    /// <summary>The duration.</summary>
    public TimeSpan Value { get; }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is shorter than one millisecond.
    /// </summary>
    public static Result<LoadDuration, string> Parse(TimeSpan value)
    {
        if (value < TimeSpan.FromMilliseconds(1))
        {
            return new Result<LoadDuration, string>.Failure($"Load duration must be at least 1 ms (got: {value})");
        }

        var duration = new LoadDuration(value);
        return new Result<LoadDuration, string>.Success(duration);
    }

    /// <inheritdoc/>
    public override string ToString() => Value.ToString();
}
