using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Setup.ValueObjects;

/// <summary>
/// How many rows a database's tables hold: zero or more.
/// </summary>
public sealed record RowCount : NonNegative<int, RowCount>
{
    private RowCount(int value) : base(value) { }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is negative.
    /// </summary>
    public static Result<RowCount, string> Parse(int value) =>
        Parse(value, "Row count", v => new RowCount(v));
}
