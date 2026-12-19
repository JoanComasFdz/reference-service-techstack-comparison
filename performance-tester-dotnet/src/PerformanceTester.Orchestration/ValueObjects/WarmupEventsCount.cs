using System.Globalization;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using static PerformanceTester.Functional.Result<PerformanceTester.Orchestration.ValueObjects.WarmupEventsCount, string>;

namespace PerformanceTester.Orchestration.ValueObjects;

/// <summary>
/// Event count for the warmup phase: 0 to 100,000. Inherits from <see cref="EventCount"/> so it can be passed
/// wherever an <see cref="EventCount"/> is expected.
/// </summary>
public sealed record WarmupEventsCount : EventCount
{
    /// <summary>The most events a warmup publishes.</summary>
    public const int Maximum = 100000;

    private WarmupEventsCount(int value) : base(value) { }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is outside 0 to <see cref="Maximum"/>. Hides
    /// <see cref="EventCount.Parse(int)"/>, so <c>WarmupEventsCount.Parse</c> returns a warmup count.
    /// </summary>
    public static new Result<WarmupEventsCount, string> Parse(int value)
    {
        if (value is < 0 or > Maximum)
        {
            var message = string.Create(
                CultureInfo.InvariantCulture,
                $"Warmup event count must be between 0 and {Maximum} (got: {value})");
            return new Failure(message);
        }

        var count = new WarmupEventsCount(value);
        return new Success(count);
    }
}
