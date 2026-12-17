using PerformanceTester.Functional;

namespace PerformanceTester.Orchestration.ValueObjects;

public sealed record InactivityTimeout : DurationValue
{
    private InactivityTimeout(TimeSpan value) : base(value) { }

    public static Result<InactivityTimeout, string> Parse(string duration) =>
        Parse(duration, "inactivity timeout", v => new InactivityTimeout(v));
}
