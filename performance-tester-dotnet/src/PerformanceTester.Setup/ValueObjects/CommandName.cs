using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Setup.ValueObjects;

/// <summary>
/// The program a build step or the service's start runs, such as <c>go</c>, <c>docker</c> or <c>bin/service</c>. Never
/// empty; trimmed.
/// </summary>
public sealed record CommandName : NonEmptyString
{
    private CommandName(string value) : base(value) { }

    /// <summary>Parses <paramref name="value"/>. Fails when it is empty or whitespace.</summary>
    public static Result<CommandName, string> Parse(string value) => Parse(value, "Command", v => new CommandName(v));
}
