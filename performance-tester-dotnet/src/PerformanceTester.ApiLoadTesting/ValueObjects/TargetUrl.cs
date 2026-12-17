using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.ApiLoadTesting.ValueObjects;

/// <summary>
/// The endpoint the load test calls, for example <c>http://localhost:8094/kpi</c>. An absolute URL.
/// </summary>
public sealed record TargetUrl : Url
{
    private TargetUrl(string value) : base(value) { }

    /// <summary>
    /// Parses <paramref name="value"/>. Fails when it is empty or not an absolute URL.
    /// </summary>
    public static Result<TargetUrl, string> Parse(string value) => Create(value, "Target URL", v => new TargetUrl(v));
}
