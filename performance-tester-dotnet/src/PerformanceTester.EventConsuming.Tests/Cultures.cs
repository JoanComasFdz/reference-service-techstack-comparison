using System.Globalization;

namespace PerformanceTester.EventConsuming.Tests;

/// <summary>
/// Runs code under another culture, to check that what it writes doesn't depend on the machine's.
/// </summary>
internal static class Cultures
{
    /// <summary>Finnish: a comma for decimals, and U+2212 (−) as the minus sign.</summary>
    public static readonly CultureInfo Finnish = CultureInfo.GetCultureInfo("fi-FI");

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
