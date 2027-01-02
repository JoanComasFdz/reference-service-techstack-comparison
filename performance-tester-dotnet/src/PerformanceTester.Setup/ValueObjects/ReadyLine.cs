using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Setup.ValueObjects;

/// <summary>
/// Text the service prints once it is ready to take events, such as <c>HTTP server listening</c>: the launch waits for a
/// line of its output that contains it. Never empty; trimmed.
/// </summary>
public sealed record ReadyLine : NonEmptyString
{
    private ReadyLine(string value) : base(value) { }

    /// <summary>Parses <paramref name="value"/>. Fails when it is empty or whitespace.</summary>
    public static Result<ReadyLine, string> Parse(string value) => Parse(value, "Ready line", v => new ReadyLine(v));
}
