using PerformanceTester.Functional;

namespace PerformanceTester.Cli.E2E.Infrastructure.Vocabulary;

/// <summary>
/// How the CLI writes a duration, and how a user types one: a whole number of hours, minutes or seconds
/// ("2h", "5m", "30s").
/// </summary>
public static class Duration
{
    public static string ToShownText(TimeSpan duration) => duration switch
    {
        { TotalHours: >= 1 } when duration.TotalHours % 1 == 0 => $"{duration.TotalHours:0}h",
        { TotalMinutes: >= 1 } when duration.TotalMinutes % 1 == 0 => $"{duration.TotalMinutes:0}m",
        _ => $"{duration.TotalSeconds:0}s"
    };

    /// <summary>The duration shown as <paramref name="shown"/>; none when it isn't one.</summary>
    public static Option<TimeSpan> Read(string shown)
    {
        if (shown.Length < 2 || !int.TryParse(shown[..^1], out var amount))
        {
            return new Option<TimeSpan>.None();
        }

        Option<TimeSpan> unit = shown[^1] switch
        {
            's' => new Option<TimeSpan>.Some(TimeSpan.FromSeconds(1)),
            'm' => new Option<TimeSpan>.Some(TimeSpan.FromMinutes(1)),
            'h' => new Option<TimeSpan>.Some(TimeSpan.FromHours(1)),
            _ => new Option<TimeSpan>.None()
        };
        return unit.Select(one => one * amount);
    }
}
