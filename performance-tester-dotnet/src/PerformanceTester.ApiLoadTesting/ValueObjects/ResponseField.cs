using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.ApiLoadTesting.ValueObjects;

/// <summary>
/// A field of a call's JSON answer that must hold a whole number for the call to count as a success, such as
/// <c>id</c>. Never empty; trimmed.
/// </summary>
public sealed record ResponseField : NonEmptyString
{
    private ResponseField(string value) : base(value) { }

    /// <summary>Parses <paramref name="value"/>. Fails when it is empty.</summary>
    public static Result<ResponseField, string> Parse(string value) => Parse(value, "Response field", v => new ResponseField(v));
}
