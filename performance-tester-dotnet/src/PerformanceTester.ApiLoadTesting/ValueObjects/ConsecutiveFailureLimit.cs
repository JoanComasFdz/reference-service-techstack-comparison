using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.ApiLoadTesting.ValueObjects;

/// <summary>
/// After how many failed requests in a row a virtual user aborts the test. Never negative; zero never aborts.
/// </summary>
public sealed record ConsecutiveFailureLimit : NonNegative<int, ConsecutiveFailureLimit>
{
    private ConsecutiveFailureLimit(int value) : base(value) { }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is negative.
    /// </summary>
    public static Result<ConsecutiveFailureLimit, string> Parse(int value) =>
        Parse(value, "Consecutive failure limit", v => new ConsecutiveFailureLimit(v));
}
