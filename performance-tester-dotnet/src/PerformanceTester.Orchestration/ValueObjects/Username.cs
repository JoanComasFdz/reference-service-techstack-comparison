using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Orchestration.ValueObjects;

public sealed record Username : NonEmptyString
{
    private Username(string value) : base(value) { }

    public static Result<Username, string> Parse(string value) => Parse(value, "Username", v => new Username(v));
}
