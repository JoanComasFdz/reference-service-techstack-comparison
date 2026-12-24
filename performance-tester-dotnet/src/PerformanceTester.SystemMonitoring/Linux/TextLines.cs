namespace PerformanceTester.SystemMonitoring.Linux;

/// <summary>
/// The lines of a text file or a command's output, so that no value read from one holds a line break.
/// </summary>
internal static class TextLines
{
    private static readonly string[] LineBreaks = ["\r\n", "\r", "\n"];

    /// <summary>
    /// The lines of <paramref name="text"/>, split at any line break (<c>\n</c>, <c>\r\n</c> or <c>\r</c>), as
    /// <see cref="File.ReadAllLines(string)"/> does.
    /// </summary>
    public static IReadOnlyList<string> Split(string text) => text.Split(LineBreaks, StringSplitOptions.None);

    /// <summary>
    /// The <c>key: value</c> or <c>key=value</c> pairs of <paramref name="text"/>, split at the first
    /// <paramref name="separator"/>, the key trimmed, in the file's order; lines without it are left out.
    /// </summary>
    public static IReadOnlyList<KeyValuePair<string, string>> SplitPairs(string text, char separator) =>
        Split(text)
            .Select(line => line.Split(separator, 2))
            .Where(parts => parts.Length == 2)
            .Select(parts => KeyValuePair.Create(parts[0].Trim(), parts[1]))
            .ToList();
}
