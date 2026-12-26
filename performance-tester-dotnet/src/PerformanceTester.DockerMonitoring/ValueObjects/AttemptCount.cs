using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.DockerMonitoring.ValueObjects;

/// <summary>
/// How many connection attempts in a row have failed. Never negative.
/// </summary>
public sealed record AttemptCount : NonNegative<int, AttemptCount>
{
    private AttemptCount(int value) : base(value) { }

    /// <summary>No failed attempts.</summary>
    public static AttemptCount Zero { get; } = new(0);

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is negative.
    /// </summary>
    public static Result<AttemptCount, string> Parse(int value) => Parse(value, "Attempt count", v => new AttemptCount(v));

    /// <summary>
    /// The count after one more failed attempt. Can't fail.
    /// </summary>
    public AttemptCount Next() => new(Value + 1);
}
