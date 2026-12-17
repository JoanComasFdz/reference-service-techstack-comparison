using PerformanceTester.Functional;

namespace PerformanceTester.ProcessMonitoring.ValueObjects;

/// <summary>
/// The time between two samples. Always positive.
/// </summary>
public sealed record SamplingInterval
{
    private SamplingInterval(TimeSpan value) => Value = value;

    /// <summary>The interval.</summary>
    public TimeSpan Value { get; }

    /// <summary>500 ms, the interval used unless another is configured.</summary>
    public static SamplingInterval Default { get; } = new(TimeSpan.FromMilliseconds(500));

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is zero or negative.
    /// </summary>
    public static Result<SamplingInterval, string> Parse(TimeSpan value) =>
        value > TimeSpan.Zero
            ? new Result<SamplingInterval, string>.Success(new SamplingInterval(value))
            : new Result<SamplingInterval, string>.Failure($"Sampling interval must be positive (got: {value})");

    /// <inheritdoc/>
    public override string ToString() => Value.ToString();
}
