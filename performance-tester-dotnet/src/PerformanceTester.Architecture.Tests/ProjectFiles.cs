namespace PerformanceTester.Architecture.Tests;

/// <summary>The project files of the solution, read from disk.</summary>
internal static class ProjectFiles
{
    /// <summary>Every <c>.csproj</c> under <c>src/</c>.</summary>
    public static IReadOnlyList<ProjectFile> ReadUnderSrc()
    {
        var src = SourceFiles.FindSrcFolder();
        var files = Directory.EnumerateFiles(src, "*.csproj", SearchOption.AllDirectories);
        return files.Select(file => Read(src, file)).ToList();
    }

    private static ProjectFile Read(string src, string file)
    {
        var relativePath = Path.GetRelativePath(src, file).Replace('\\', '/');
        var xml = File.ReadAllText(file);
        return new ProjectFile(relativePath, xml);
    }
}
