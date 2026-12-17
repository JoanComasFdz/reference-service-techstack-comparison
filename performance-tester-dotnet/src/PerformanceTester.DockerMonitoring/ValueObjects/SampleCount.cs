using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.DockerMonitoring.ValueObjects;

/// <summary>
/// How many metric samples have been collected for a container. Never negative.
/// </summary>
public sealed record SampleCount : NonNegativeInt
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
