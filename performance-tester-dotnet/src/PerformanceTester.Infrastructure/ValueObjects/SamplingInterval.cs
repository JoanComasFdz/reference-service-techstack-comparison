using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// The time between two samples of a monitor (process or system). Always positive.
/// </summary>
public sealed record SamplingInterval
{
    private SamplingInterval(TimeSpan value) => Value = value;

    /// <summary>The interval.</summary>
    public TimeSpan Value { get; }

    private static TimeSpan DefaultValue => TimeSpan.FromMilliseconds(500);
    /// <summary>500 ms, the interval used unless another is configured.</summary>
    public static SamplingInterval Default { get; } = new(DefaultValue);

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is zero or negative.
    /// </summary>
    public static Result<SamplingInterval, string> Parse(TimeSpan value)
    {
        if (value <= TimeSpan.Zero)
        {
            return new Result<SamplingInterval, string>.Failure($"Sampling interval must be positive (got: {value})");
        }

        var interval = new SamplingInterval(value);
        return new Result<SamplingInterval, string>.Success(interval);
    }

    /// <inheritdoc/>
    public override string ToString() => Value.ToString();
}
