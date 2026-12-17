using PerformanceTester.Functional;

namespace PerformanceTester.Orchestration.ValueObjects;

public sealed record ApiDuration : DurationValue
{
    private ApiDuration(TimeSpan value) : base(value) { }

    public static Result<ApiDuration, string> Parse(string duration) =>
        Parse(duration, "API duration", v => new ApiDuration(v));
}
