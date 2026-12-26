using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.ApiLoadTesting.ValueObjects;

/// <summary>
/// A rate of HTTP requests, per second. Never negative.
/// </summary>
public sealed record RequestsPerSecond : NonNegative<double, RequestsPerSecond>
{
    private RequestsPerSecond(double value) : base(value) { }

    /// <summary>No requests: the rate when there is no time to divide by.</summary>
    public static RequestsPerSecond Zero { get; } = new(0);

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is negative.
    /// </summary>
    public static Result<RequestsPerSecond, string> Parse(double value) => Parse(value, "Requests per second", v => new RequestsPerSecond(v));
}
