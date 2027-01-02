using System.Text.RegularExpressions;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Setup.ValueObjects;

/// <summary>
/// The name of an environment variable the service is started with, such as <c>DB_HOST</c> or
/// <c>Postgres__Host</c>: letters, digits and underscores, not starting with a digit.
/// </summary>
public sealed partial record EnvironmentVariableName : NonEmptyString
{
    private EnvironmentVariableName(string value) : base(value) { }

    /// <summary>Parses <paramref name="value"/>. Fails when it is empty or not a portable variable name.</summary>
    public static Result<EnvironmentVariableName, string> Parse(string value) =>
        from name in Parse(value, "Environment variable", v => new EnvironmentVariableName(v))
        from portable in RequirePortable(name)
        select portable;

    private static Result<EnvironmentVariableName, string> RequirePortable(EnvironmentVariableName name)
    {
        if (!PortableName().IsMatch(name.Value))
        {
            return new Result<EnvironmentVariableName, string>.Failure(
                $"Environment variable must be letters, digits and underscores, not starting with a digit (got: '{name.Value}')");
        }

        return new Result<EnvironmentVariableName, string>.Success(name);
    }

    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]*$")]
    private static partial Regex PortableName();
}
