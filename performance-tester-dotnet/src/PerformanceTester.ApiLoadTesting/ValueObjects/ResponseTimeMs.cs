using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.ApiLoadTesting.ValueObjects;

/// <summary>
/// How long a request took, as k6 timed it, in milliseconds. Never negative.
/// </summary>
public sealed record ResponseTimeMs : NonNegative<double, ResponseTimeMs>
{
    private ResponseTimeMs(double value) : base(value) { }

    /// <summary>No time: the value when no request was timed.</summary>
    public static ResponseTimeMs Zero { get; } = new(0);

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is negative.
    /// </summary>
    public static Result<ResponseTimeMs, string> Parse(double value) => Parse(value, "Response time", v => new ResponseTimeMs(v));
}
