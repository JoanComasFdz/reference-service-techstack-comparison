using System.Text.RegularExpressions;
using PerformanceTester.Functional;
using PerformanceTester.Setup.Launching;

namespace PerformanceTester.Setup.ValueObjects;

/// <summary>
/// The value of an environment variable the service is started with, as a profile writes it: text with placeholders
/// for where the tester's PostgreSQL, RabbitMQ and the service's port are, such as
/// <c>postgres://{{postgres.user}}:{{postgres.password}}@{{postgres.host}}:{{postgres.port}}/{{postgres.database}}</c>.
/// Every placeholder is a known one (<see cref="PlaceholderNames"/>); the value may be empty.
/// </summary>
public sealed partial record EnvironmentValue
{
    private EnvironmentValue(string template) => Template = template;

    /// <summary>
    /// The placeholders a value may hold: <c>postgres.host</c>, <c>postgres.port</c>, <c>postgres.user</c>,
    /// <c>postgres.password</c>, <c>postgres.database</c>, <c>rabbitmq.host</c>, <c>rabbitmq.port</c>,
    /// <c>rabbitmq.user</c>, <c>rabbitmq.password</c>, <c>rabbitmq.vhost</c>, <c>rabbitmq.url</c> and <c>port</c> (the
    /// service's).
    /// </summary>
    public static IReadOnlyList<string> PlaceholderNames => ConnectionValues.Names;

    /// <summary>The text, placeholders included.</summary>
    public string Template { get; }

    /// <summary>Parses <paramref name="template"/>. Fails, naming each one, when a placeholder isn't known.</summary>
    public static Result<EnvironmentValue, string> Parse(string template)
    {
        var matches = Placeholder().Matches(template);
        var unknown = matches
            .Select(match => match.Groups[1].Value)
            .Where(name => !ConnectionValues.Names.Contains(name, StringComparer.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (unknown.Count > 0)
        {
            var unknownPlaceholders = unknown.Select(ToPlaceholder);
            var knownPlaceholders = ConnectionValues.Names.Select(ToPlaceholder);
            var named = string.Join(", ", unknownPlaceholders);
            var known = string.Join(", ", knownPlaceholders);
            return new Result<EnvironmentValue, string>.Failure($"Unknown placeholder {named} (known: {known})");
        }

        var value = new EnvironmentValue(template);
        return new Result<EnvironmentValue, string>.Success(value);
    }

    /// <summary>The text with each placeholder replaced by its value in <paramref name="values"/>.</summary>
    internal string Render(ConnectionValues values) =>
        Placeholder().Replace(Template, match => values.Find(match.Groups[1].Value));

    private static string ToPlaceholder(string name) => $"{{{{{name}}}}}";

    /// <summary>The template, placeholders included: it shows no password.</summary>
    public override string ToString() => Template;

    [GeneratedRegex(@"\{\{\s*([a-z.]+)\s*\}\}")]
    private static partial Regex Placeholder();
}
