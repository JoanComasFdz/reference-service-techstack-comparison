using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Orchestration.ValueObjects;

public sealed record Host : NonEmptyString
{
    private Host(string value) : base(value) { }

    public static Result<Host, string> Parse(string value) => Parse(value, "Host", v => new Host(v));
}
