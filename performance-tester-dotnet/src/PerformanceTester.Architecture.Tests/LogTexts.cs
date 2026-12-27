using System.Text.RegularExpressions;

namespace PerformanceTester.Architecture.Tests;

/// <summary>
/// The texts that more than one log event writes. The file template doesn't print where a line comes from, so a reader
/// finds the place by searching the code for the line's text: it must lead to one <c>[LoggerMessage]</c> function,
/// whose one caller is the place (the baseline's "a log function is called from one place").
/// </summary>
internal static partial class LogTexts
{
    private static readonly string[] SkippedProjectSuffixes = [".Tests", ".IntegrationTests", ".E2E", ".Analyzers", ".IntegrationTesting", ".Testing"];

    /// <summary>Each text that more than one log event in <paramref name="files"/>' production code writes, with the files.</summary>
    /// <param name="files">Each file's path relative to <c>src/</c>, with '/', and its text.</param>
    public static IReadOnlyList<string> FindShared(IReadOnlyList<(string Path, string Text)> files) =>
        files
            .Where(file => IsProduction(file.Path))
            .SelectMany(file => LoggerMessageText().Matches(file.Text).Select(match => (file.Path, Message: match.Groups["message"].Value)))
            .GroupBy(written => written.Message, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => $"\"{group.Key}\": {string.Join(", ", group.Select(written => written.Path))}")
            .ToList();

    private static bool IsProduction(string path)
    {
        var project = path[..path.IndexOf('/')];
        return !SkippedProjectSuffixes.Any(suffix => project.EndsWith(suffix, StringComparison.Ordinal));
    }

    [GeneratedRegex(@"\[LoggerMessage\([^\]]*?\bMessage\s*=\s*""(?<message>(?:[^""\\]|\\.)*)""", RegexOptions.Singleline)]
    private static partial Regex LoggerMessageText();
}
