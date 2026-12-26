using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.ApiLoadTesting.ValueObjects;

/// <summary>
/// How many lines of k6's output couldn't be read. Never negative.
/// </summary>
public sealed record LineCount : NonNegative<int, LineCount>
{
    private LineCount(int value) : base(value) { }

    /// <summary>No lines yet.</summary>
    public static LineCount Zero { get; } = new(0);

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is negative.
    /// </summary>
    public static Result<LineCount, string> Parse(int value) => Parse(value, "Line count", v => new LineCount(v));

    /// <summary>
    /// The count after one more line. Can't fail: one more than a valid count is a valid count.
    /// </summary>
    public LineCount Next() => new(Value + 1);
}
