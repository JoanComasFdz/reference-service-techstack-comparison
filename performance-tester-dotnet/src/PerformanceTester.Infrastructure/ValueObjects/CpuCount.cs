using System.Globalization;
using PerformanceTester.Functional;
using static PerformanceTester.Functional.Result<PerformanceTester.Infrastructure.ValueObjects.CpuCount, string>;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>
/// Number of logical CPU cores. Must be at least 1.
/// </summary>
public sealed record CpuCount : NonNegative<int, CpuCount>
{
    private CpuCount(int value) : base(value) { }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is less than 1.
    /// </summary>
    public static Result<CpuCount, string> Parse(int value)
    {
        if (value < 1)
        {
            var message = string.Create(CultureInfo.InvariantCulture, $"CPU count must be at least 1 (got: {value})");
            return new Failure(message);
        }

        var count = new CpuCount(value);
        return new Success(count);
    }
}
