using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Text;

namespace PerformanceTester.SystemMonitoring.Linux;

/// <summary>
/// The distribution's name from the text of <c>/etc/os-release</c>, whose lines are <c>KEY=value</c> or
/// <c>KEY="value"</c>.
/// </summary>
internal static class OsRelease
{
    /// <summary>The file's path.</summary>
    public const string Path = "/etc/os-release";

    /// <summary>
    /// <c>PRETTY_NAME</c> ("Ubuntu 24.04.3 LTS"); without it, <c>NAME</c> and <c>VERSION_ID</c> ("Fedora Linux 41"),
    /// or <c>NAME</c> alone. None when there is no name at all. A key given twice takes its last value, as a shell
    /// sourcing the file would. The values are cleaned of control characters.
    /// </summary>
    public static Option<string> ReadDistroName(string text)
    {
        var values = TextLines.SplitPairs(text, '=')
            .GroupBy(pair => pair.Key, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => ReadLastValue(group), StringComparer.Ordinal);
        var prettyName = values.GetValueOrDefault("PRETTY_NAME", string.Empty);
        var name = values.GetValueOrDefault("NAME", string.Empty);
        var versionId = values.GetValueOrDefault("VERSION_ID", string.Empty);
        if (prettyName.Length > 0)
        {
            return new Option<string>.Some(prettyName);
        }

        if (name.Length > 0 && versionId.Length > 0)
        {
            return new Option<string>.Some($"{name} {versionId}");
        }

        return values.TryGetValue("NAME", out var nameAlone)
            ? new Option<string>.Some(nameAlone)
            : new Option<string>.None();
    }

    // A key given twice takes its last value, unquoted and cleaned of control characters.
    private static string ReadLastValue(IGrouping<string, KeyValuePair<string, string>> group)
    {
        var unquoted = group.Last().Value.Trim('"');
        return ControlCharacters.Clean(unquoted);
    }
}
