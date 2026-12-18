using System.Text.RegularExpressions;

namespace PerformanceTester.Infrastructure.Text;

/// <summary>
/// Cleans text that comes from outside the tester (a process's name or command line, a file someone edited) so it
/// stays on one line wherever it is shown.
/// </summary>
public static partial class ControlCharacters
{
    /// <summary>
    /// <paramref name="text"/> with each run of control characters (line breaks, tabs, …) replaced by one space,
    /// and trimmed: <c>"my\nservice"</c> becomes <c>"my service"</c>. Never fails.
    /// </summary>
    public static string Clean(string text)
    {
        var spaced = Runs().Replace(text, " ");
        return spaced.Trim();
    }

    [GeneratedRegex(@"\p{Cc}+")]
    private static partial Regex Runs();
}
