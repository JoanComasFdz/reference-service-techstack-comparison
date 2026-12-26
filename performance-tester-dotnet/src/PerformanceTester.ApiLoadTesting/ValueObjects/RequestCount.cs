using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.ApiLoadTesting.ValueObjects;

/// <summary>
/// How many requests k6 has made, or how many of them failed. Never negative.
/// </summary>
public sealed record RequestCount : NonNegative<int, RequestCount>
{
    private RequestCount(int value) : base(value) { }

    /// <summary>No requests yet.</summary>
    public static RequestCount Zero { get; } = new(0);

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is negative.
    /// </summary>
    public static Result<RequestCount, string> Parse(int value) => Parse(value, "Request count", v => new RequestCount(v));

    /// <summary>
    /// The count after one more request. Can't fail: one more than a valid count is a valid count.
    /// </summary>
    public RequestCount Next() => new(Value + 1);
}
