using System.Net;
using System.Text.RegularExpressions;

namespace PerformanceTester.Architecture.Tests;

/// <summary>
/// Pure: every code name a document quotes (in Markdown backticks or an HTML <c>code</c> element) exists in the
/// source, so a rule's example or a README's type that was renamed or removed fails the build. A code name is
/// PascalCase with at least two words (<c>EventConsumer</c>, <c>ToBaseName</c>); a single word or an acronym is
/// left out, since it may be plain text.
/// </summary>
public static partial class DocIdentifiers
{
    /// <summary>Names the docs quote on purpose though no code has them: what must not be written, and a test filter's property.</summary>
    private static readonly HashSet<string> Examples = ["BuildDependencies", "FullyQualifiedName", "TextIs"];

    /// <summary>The Playbook's rules, copied unchanged: their examples are the Playbook's, not this code's.</summary>
    private const string Baseline = "docs/coding-guidelines/coding-rules-csharp.md";

    /// <summary>Each quoted code name that no source file has, as <c>"document: name"</c>.</summary>
    /// <param name="docs">The documents to read.</param>
    /// <param name="sources">The text of every source and project file.</param>
    public static IReadOnlyList<string> FindMissing(IReadOnlyList<DocFile> docs, IReadOnlyList<string> sources)
    {
        var known = sources
            .SelectMany(source => Word().Matches(source))
            .Select(match => match.Value)
            .ToHashSet(StringComparer.Ordinal);
        var missing =
            from doc in docs
            where doc.RelativePath != Baseline
            from quoted in ReadQuoted(doc)
            from match in CodeName().Matches(quoted)
            let name = match.Value
            where !known.Contains(name) && !IsPlaceholder(name)
            select $"{doc.RelativePath}: {name}";
        return missing.Distinct().ToList();
    }

    // AddXxx, XxxSystem: a placeholder for any slice.
    private static bool IsPlaceholder(string name) => Examples.Contains(name) || name.Contains("Xxx", StringComparison.Ordinal);

    private static IEnumerable<string> ReadQuoted(DocFile doc)
    {
        var isPage = doc.RelativePath.EndsWith(".html", StringComparison.Ordinal);
        return isPage
            ? CodeElement().Matches(doc.Text).Select(match => DecodeHtml(match.Groups["code"].Value))
            : Backticks().Matches(doc.Text).Select(match => match.Groups["code"].Value);
    }

    private static string DecodeHtml(string code)
    {
        var text = Tag().Replace(code, string.Empty);
        return WebUtility.HtmlDecode(text);
    }

    [GeneratedRegex(@"`(?<code>[^`\n]+)`")]
    private static partial Regex Backticks();

    [GeneratedRegex(@"<code>(?<code>.*?)</code>", RegexOptions.Singleline)]
    private static partial Regex CodeElement();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex Tag();

    // Not part of a path or a file name: "Queues/ManagementApi.cs" quotes a file, which DocReferences checks.
    [GeneratedRegex(@"(?<![\w./-])[A-Z][a-z0-9]+(?:[A-Z][a-z0-9]*)+\b(?!\.cs)")]
    private static partial Regex CodeName();

    [GeneratedRegex(@"[A-Za-z_][A-Za-z0-9_]*")]
    private static partial Regex Word();
}
