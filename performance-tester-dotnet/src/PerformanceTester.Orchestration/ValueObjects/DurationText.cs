using System.Globalization;
using System.Text.RegularExpressions;
using PerformanceTester.Functional;

namespace PerformanceTester.Orchestration.ValueObjects;

/// <summary>
/// A duration as the user types it: <c>&lt;number&gt;&lt;unit&gt;</c> (<c>30s</c>, <c>5m</c>, <c>2h</c>). Read with
/// <see cref="Parse"/>, written with <see cref="Format"/> (the console's configuration table and the report). Pure.
/// </summary>
public static partial class DurationText
{
    // ASCII digits only: \d also matches other scripts' digits, which int.Parse can't read.
    [GeneratedRegex(@"^([0-9]+)([smh])$", RegexOptions.Compiled)]
    private static partial Regex DurationPattern();

    /// <summary>
    /// Parses <paramref name="duration"/>, case and surrounding spaces ignored. Fails when the text has another shape,
    /// or names a duration longer than a <see cref="TimeSpan"/> can hold; the message names the duration
    /// <paramref name="displayName"/>.
    /// </summary>
    public static Result<TimeSpan, string> Parse(string duration, string displayName)
    {
        if (string.IsNullOrWhiteSpace(duration))
        {
            return new Result<TimeSpan, string>.Failure(
                $"Invalid {displayName} format: '{duration}'. Expected format: <number><unit> (e.g., 30s, 5m, 2h)");
        }

        var normalized = duration.Trim().ToLowerInvariant();
        var match = DurationPattern().Match(normalized);
        if (!match.Success)
        {
            return new Result<TimeSpan, string>.Failure(
                $"Invalid {displayName} format: '{duration}'. Expected format: <number><unit> (e.g., 30s, 5m, 2h)");
        }

        var number = match.Groups[1].Value;
        var unit = match.Groups[2].Value;

        // The pattern only matches s, m or h.
        var maximum = unit switch
        {
            "s" => TimeSpan.MaxValue.TotalSeconds,
            "m" => TimeSpan.MaxValue.TotalMinutes,
            _ => TimeSpan.MaxValue.TotalHours,
        };
        if (!long.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var value) || value > maximum)
        {
            return new Result<TimeSpan, string>.Failure($"Invalid {displayName}: '{duration}' is too long");
        }

        var time = unit switch
        {
            "s" => TimeSpan.FromSeconds(value),
            "m" => TimeSpan.FromMinutes(value),
            _ => TimeSpan.FromHours(value),
        };
        return new Result<TimeSpan, string>.Success(time);
    }

    /// <summary>
    /// <paramref name="duration"/> in whole hours, else whole minutes, else seconds (up to three decimals), in the
    /// invariant culture: <c>2h</c>, <c>90m</c>, <c>90s</c>, <c>1.5s</c>. What <see cref="Parse"/> reads, for every
    /// whole number of seconds.
    /// </summary>
    public static string Format(TimeSpan duration) => duration switch
    {
        { TotalHours: >= 1 } when duration.TotalHours % 1 == 0 => string.Create(CultureInfo.InvariantCulture, $"{duration.TotalHours:0}h"),
        { TotalMinutes: >= 1 } when duration.TotalMinutes % 1 == 0 => string.Create(CultureInfo.InvariantCulture, $"{duration.TotalMinutes:0}m"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{duration.TotalSeconds:0.###}s"),
    };
}
