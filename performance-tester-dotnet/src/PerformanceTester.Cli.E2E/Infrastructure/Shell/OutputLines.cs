using System.Text.RegularExpressions;

namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

/// <summary>Finding a part of the CLI's output in the lines the terminal shows.</summary>
internal static partial class OutputLines
{
    /// <summary>The lines after <paramref name="heading"/> (e.g. "Options:"), up to the next blank line.</summary>
    public static IReadOnlyList<string> ReadSection(IReadOnlyList<string> lines, string heading)
    {
        var start = lines.ToList().FindIndex(line => line.Trim() == heading);
        if (start < 0)
        {
            return [];
        }

        return lines.Skip(start + 1)
            .SkipWhile(string.IsNullOrWhiteSpace)
            .TakeWhile(line => !string.IsNullOrWhiteSpace(line))
            .ToList();
    }

    /// <summary>
    /// A table the CLI writes as <c>"  {label,-20}{value}"</c> under <c>=== heading ===</c>; a row with no label
    /// separates groups.
    /// </summary>
    public static IReadOnlyList<(string Label, string Value)> ReadTable(IReadOnlyList<string> lines, string heading)
    {
        var start = lines.ToList().FindIndex(line => line.Trim() == $"=== {heading} ===");
        if (start < 0)
        {
            return [];
        }

        // Background services log while the table is written: their lines land among its rows.
        return lines.Skip(start + 1)
            .Where(line => !LogLine().IsMatch(line))
            .TakeWhile(line => string.IsNullOrWhiteSpace(line) || line.StartsWith("  ", StringComparison.Ordinal))
            .Where(line => line.Length > 22)
            .Select(line => (line[2..22].Trim(), line[22..].Trim()))
            .ToList();
    }

    // "[13:14:22 INF] EventConsumer connecting to RabbitMQ..."
    [GeneratedRegex(@"^\[\d{2}:\d{2}:\d{2}Z? [A-Z]{3}\]")]
    private static partial Regex LogLine();
}
