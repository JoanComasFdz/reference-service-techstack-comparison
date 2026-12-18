using System.Globalization;

namespace PerformanceTester.Cli.Tests;

/// <summary>
/// Runs code under another culture, to check what the CLI prints doesn't depend on the machine's.
/// </summary>
internal static class Cultures
{
    /// <summary>German: a comma for decimals and a dot between thousands.</summary>
    public static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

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
