using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using static PerformanceTester.Functional.Result<PerformanceTester.Orchestration.ValueObjects.WarmupApiCallsCount, string>;

namespace PerformanceTester.Orchestration.ValueObjects;

/// <summary>
/// Value object representing the number of API calls during warmup: 0 to 1,000.
/// </summary>
public sealed record WarmupApiCallsCount : NonNegativeInt
{
    /// <summary>The most API calls a warmup makes.</summary>
    public const int Maximum = 1000;

    private WarmupApiCallsCount(int value) : base(value) { }

    public static Result<WarmupApiCallsCount, string> Parse(int value)
    {
        if (value is < 0 or > Maximum)
        {
            return new Failure($"Warmup API call count must be between 0 and {Maximum} (got: {value})");
        }

        var count = new WarmupApiCallsCount(value);
        return new Success(count);
    }
}
