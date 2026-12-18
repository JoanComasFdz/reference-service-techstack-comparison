using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using static PerformanceTester.Functional.Result<PerformanceTester.Orchestration.ValueObjects.WarmupEventsCount, string>;

namespace PerformanceTester.Orchestration.ValueObjects;

/// <summary>
/// Event count for the warmup phase: 0 to 10,000. Inherits from <see cref="EventCount"/> so it can be passed
/// wherever an <see cref="EventCount"/> is expected.
/// </summary>
public sealed record WarmupEventsCount : EventCount
{
    /// <summary>The most events a warmup publishes.</summary>
    public const int Maximum = 10000;

    private WarmupEventsCount(int value) : base(value) { }

    public static Result<WarmupEventsCount, string> Parse(int value)
    {
        if (value is < 0 or > Maximum)
        {
            return new Failure($"Warmup event count must be between 0 and {Maximum} (got: {value})");
        }

        var count = new WarmupEventsCount(value);
        return new Success(count);
    }
}
