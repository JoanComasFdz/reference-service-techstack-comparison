namespace PerformanceTester.Architecture.Tests;

/// <summary>The documents of the tester, read from disk.</summary>
internal static class DocFiles
{
    private static readonly string[] Patterns = ["*.md", "how-it-works*.html"];

    private static readonly string[] SkippedFolders = ["/bin/", "/obj/", "/test-results/", "/node_modules/"];

    /// <summary>Every Markdown file and how-it-works page under the tester's folder (the one that holds <c>src/</c>), build output left out.</summary>
    public static IReadOnlyList<DocFile> ReadUnderTester()
    {
        var src = SourceFiles.FindSrcFolder();
        var tester = Directory.GetParent(src)?.FullName ?? throw new InvalidOperationException($"{src} has no parent folder.");
        var files = Patterns.SelectMany(pattern => Directory.EnumerateFiles(tester, pattern, SearchOption.AllDirectories));
        return files
            .Select(file => Read(tester, file))
            .Where(doc => !SkippedFolders.Any(folder => $"/{doc.RelativePath}".Contains(folder, StringComparison.Ordinal)))
            .ToList();
    }

    private static DocFile Read(string tester, string file)
    {
        var relativePath = Path.GetRelativePath(tester, file).Replace('\\', '/');
        var text = File.ReadAllText(file);
        return new DocFile(relativePath, text);
    }
}
