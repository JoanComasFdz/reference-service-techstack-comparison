using System.Globalization;

namespace PerformanceTester.Testing;

/// <summary>
/// Runs code under another culture, to check that what it reads or writes doesn't depend on the machine's.
/// </summary>
public static class Cultures
{
    /// <summary>German: a comma for decimals, a dot between thousands, and month names in German.</summary>
    public static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    /// <summary>Finnish: a comma for decimals, a dot between hours and minutes, and U+2212 (−) as the minus sign.</summary>
    public static readonly CultureInfo Finnish = CultureInfo.GetCultureInfo("fi-FI");

    /// <summary>
    /// Runs <paramref name="run"/> with <paramref name="culture"/> as the current culture, and puts the previous one
    /// back, whatever happens.
    /// </summary>
    public static T Under<T>(CultureInfo culture, Func<T> run)
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = culture;
            return run();
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
