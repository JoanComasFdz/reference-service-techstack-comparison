using PerformanceTester.Functional;

namespace PerformanceTester.Infrastructure.ValueObjects;

/// <summary>A host name or address, such as <c>localhost</c>. Never empty; trimmed.</summary>
public sealed record HostName : NonEmptyString
{
    private HostName(string value) : base(value) { }

    /// <summary>Parses <paramref name="value"/>. Fails when it is empty.</summary>
    public static Result<HostName, string> Parse(string value) => Parse(value, "Host", v => new HostName(v));
}
