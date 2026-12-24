using System.Text.RegularExpressions;

namespace PerformanceTester.Architecture.Tests;

/// <summary>
/// Pure: every source file a document names (<c>Orchestrator.cs</c>, <c>Queues/ManagementApi.cs:60</c>,
/// <c>../src/PerformanceTester.Cli/Program.cs</c>) exists under <c>src/</c>, so a rename or a delete that misses a
/// README or a how-it-works page fails the build. A name with folders matches the end of a file's path; a bare name
/// matches a file of that name in any folder.
/// </summary>
public static partial class DocReferences
{
    /// <summary>Names the rules use as made-up examples, of files that must not or need not exist.</summary>
    private static readonly HashSet<string> Examples = ["Api.cs", "X.cs", "XTests.cs"];

    private static readonly string[] Prefixes = ["performance-tester-dotnet/", "src/"];

    /// <summary>Each named file that isn't under <c>src/</c>, as <c>"document: name"</c>.</summary>
    /// <param name="docs">The documents to read.</param>
    /// <param name="sourceFiles">The <c>.cs</c> files under <c>src/</c>, relative to it, with '/'.</param>
    public static IReadOnlyList<string> FindMissing(IReadOnlyList<DocFile> docs, IReadOnlyList<string> sourceFiles)
    {
        var missing =
            from doc in docs
            from match in FileName().Matches(doc.Text)
            let named = match.Groups["path"].Value
            where !Examples.Contains(named) && !Exists(named, sourceFiles)
            select $"{doc.RelativePath}: {named}";
        return missing.Distinct().ToList();
    }

    private static bool Exists(string named, IReadOnlyList<string> sourceFiles)
    {
        var path = Normalize(named);
        return sourceFiles.Any(file => file == path || file.EndsWith($"/{path}", StringComparison.Ordinal));
    }

    // "../src/PerformanceTester.Cli/Program.cs" → "PerformanceTester.Cli/Program.cs".
    private static string Normalize(string named)
    {
        var path = named;
        while (path.StartsWith("./", StringComparison.Ordinal) || path.StartsWith("../", StringComparison.Ordinal))
        {
            var slash = path.IndexOf('/', StringComparison.Ordinal);
            path = path[(slash + 1)..];
        }

        foreach (var prefix in Prefixes)
        {
            if (path.StartsWith(prefix, StringComparison.Ordinal))
            {
                path = path[prefix.Length..];
            }
        }

        return path;
    }

    // A file name that starts with a capital and ends in .cs (not .csproj), with the folders written before it. Not
    // part of a longer path, and not after a placeholder such as <Topic>Tests.cs (an HTML tag such as <code> is lower case).
    [GeneratedRegex(@"(?<![\w./-])(?<!<[A-Z]\w*>)(?<path>(?:\.{1,2}/)*(?:[\w.-]+/)*[A-Z][\w.]*\.cs)\b")]
    private static partial Regex FileName();
}
