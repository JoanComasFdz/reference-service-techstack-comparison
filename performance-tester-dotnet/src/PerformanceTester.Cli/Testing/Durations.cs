using System.Globalization;

namespace PerformanceTester.Cli.Testing;

/// <summary>
/// Durations as the user types them. Pure.
/// </summary>
internal static class Durations
{
    /// <summary>
    /// In whole hours, else whole minutes, else seconds (up to three decimals), in the invariant culture: "2h", "5m",
    /// "30s", "1.5s".
    /// </summary>
    public static string Format(TimeSpan duration) => duration switch
    {
        { TotalHours: >= 1 } when duration.TotalHours % 1 == 0 => string.Create(CultureInfo.InvariantCulture, $"{duration.TotalHours:0}h"),
        { TotalMinutes: >= 1 } when duration.TotalMinutes % 1 == 0 => string.Create(CultureInfo.InvariantCulture, $"{duration.TotalMinutes:0}m"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{duration.TotalSeconds:0.###}s"),
    };
}
