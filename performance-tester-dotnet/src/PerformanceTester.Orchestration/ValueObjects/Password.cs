using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Orchestration.ValueObjects;

public sealed record Password : NonEmptyString
{
    private Password(string value) : base(value) { }

    public static Result<Password, string> Parse(string value) => Parse(value, "Password", v => new Password(v));

    /// <summary>Never expose password in logs or ToString().</summary>
    protected override string Shown => "***";
}
