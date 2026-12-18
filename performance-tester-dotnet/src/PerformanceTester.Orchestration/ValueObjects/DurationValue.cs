using System.Globalization;
using System.Text.RegularExpressions;
using PerformanceTester.Functional;

namespace PerformanceTester.Orchestration.ValueObjects;

public partial record DurationValue
{
    public TimeSpan Value { get; }
    protected DurationValue(TimeSpan value) => Value = value;

    // ASCII digits only: \d also matches other scripts' digits, which int.Parse can't read.
    [GeneratedRegex(@"^([0-9]+)([smh])$", RegexOptions.Compiled)]
    private static partial Regex DurationPattern();

    /// <summary>
    /// Parses <c>&lt;number&gt;&lt;unit&gt;</c> (<c>30s</c>, <c>5m</c>, <c>2h</c>), case and surrounding spaces ignored. Fails
    /// when the text has another shape, or names a duration longer than a <see cref="TimeSpan"/> can hold.
    /// </summary>
    protected static Result<T, string> Parse<T>(string duration, string displayName, Func<TimeSpan, T> factory)
        where T : DurationValue
    {
        if (string.IsNullOrWhiteSpace(duration))
        {
            return new Result<T, string>.Failure(
                $"Invalid {displayName} format: '{duration}'. Expected format: <number><unit> (e.g., 30s, 5m, 2h)");
        }

        var normalized = duration.Trim().ToLowerInvariant();
        var match = DurationPattern().Match(normalized);
        if (!match.Success)
        {
            return new Result<T, string>.Failure(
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
            return new Result<T, string>.Failure($"Invalid {displayName}: '{duration}' is too long");
        }

        var time = unit switch
        {
            "s" => TimeSpan.FromSeconds(value),
            "m" => TimeSpan.FromMinutes(value),
            _ => TimeSpan.FromHours(value),
        };
        var parsed = factory(time);
        return new Result<T, string>.Success(parsed);
    }

    // Sealed: a derived record would otherwise print itself as "Name { Value = … }".

    public sealed override string ToString() => Value.ToString();
}
