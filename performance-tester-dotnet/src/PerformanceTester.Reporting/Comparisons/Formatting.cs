using System.Globalization;
using PerformanceTester.Functional;

namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// The comparison's numbers, dates and durations as text, the same in every culture.
/// </summary>
internal static class Formatting
{
    /// <summary>
    /// <paramref name="value"/> with <paramref name="decimals"/> digits after the point; "N/A" when it isn't a number
    /// or is infinite.
    /// </summary>
    public static string FormatNumber(double value, int decimals)
    {
        return double.IsNaN(value) || double.IsInfinity(value)
            ? "N/A"
            : value.ToString($"F{decimals}", CultureInfo.InvariantCulture);
    }

    /// <summary>The value with <paramref name="decimals"/> digits after the point; "N/A" when it wasn't measured.</summary>
    public static string FormatNumber(Option<double> value, int decimals) =>
        value.Match(measured => FormatNumber(measured.Value, decimals), unmeasured => "N/A");

    /// <summary>A whole number, without separators.</summary>
    public static string FormatCount(int value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>A date as <c>yyyy-MM-dd HH:mm:ss</c>.</summary>
    public static string FormatDate(DateTime value) => value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    /// <summary>A UTC date as <c>yyyy-MM-dd HH:mm:ss UTC</c>, so a reader doesn't take it for local time.</summary>
    public static string FormatUtcDate(DateTime value) => $"{FormatDate(value)} UTC";

    /// <summary>
    /// A duration as "1h 2m 3s", "2m 3s" or "3s": whole units, rounded down, leaving out the larger units that are
    /// zero.
    /// </summary>
    public static string FormatDuration(double seconds)
    {
        var hours = (int)(seconds / 3600);
        var minutes = (int)(seconds % 3600 / 60);
        var secs = (int)(seconds % 60);
        if (hours > 0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{hours}h {minutes}m {secs}s");
        }

        if (minutes > 0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{minutes}m {secs}s");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{secs}s");
    }
}
