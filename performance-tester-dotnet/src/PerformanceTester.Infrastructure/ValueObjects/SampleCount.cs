using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// How many samples a monitor has collected (process, system or container). Never negative.
/// </summary>
public sealed record SampleCount : NonNegative<int, SampleCount>
{
    private SampleCount(int value) : base(value) { }

    /// <summary>No samples yet.</summary>
    public static SampleCount Zero { get; } = new(0);

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is negative.
    /// </summary>
    public static Result<SampleCount, string> Parse(int value) => Parse(value, "Sample count", v => new SampleCount(v));

    /// <summary>
    /// The count after one more sample. Can't fail: one more than a valid count is a valid count.
    /// </summary>
    public SampleCount Next() => new(Value + 1);
}
