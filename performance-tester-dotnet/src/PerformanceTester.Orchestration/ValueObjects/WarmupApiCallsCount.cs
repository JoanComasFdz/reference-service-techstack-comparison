using System.Globalization;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using static PerformanceTester.Functional.Result<PerformanceTester.Orchestration.ValueObjects.WarmupApiCallsCount, string>;

namespace PerformanceTester.Orchestration.ValueObjects;

/// <summary>
/// Value object representing the number of API calls during warmup, for each API: 0 to 200,000.
/// </summary>
public sealed record WarmupApiCallsCount : NonNegative<int, WarmupApiCallsCount>
{
    /// <summary>The most API calls a warmup makes.</summary>
    public const int Maximum = 200000;

    private WarmupApiCallsCount(int value) : base(value) { }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is outside 0 to <see cref="Maximum"/>.
    /// </summary>
    public static Result<WarmupApiCallsCount, string> Parse(int value)
    {
        if (value is < 0 or > Maximum)
        {
            var message = string.Create(
                CultureInfo.InvariantCulture,
                $"Warmup API call count must be between 0 and {Maximum} (got: {value})");
            return new Failure(message);
        }

        var count = new WarmupApiCallsCount(value);
        return new Success(count);
    }
}
