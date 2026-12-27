namespace PerformanceTester.Architecture.Tests;

/// <summary>The files of the solution, read from disk: the folder that holds <c>PerformanceTester.sln</c>.</summary>
internal static class SourceFiles
{
    /// <summary>Every <c>.cs</c> file under <c>src/</c>, build output left out, relative to <c>src/</c> with '/'.</summary>
    public static IReadOnlyList<string> ListUnderSrc()
    {
        var src = FindSrcFolder();
        return Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(src, file).Replace('\\', '/'))
            .Where(file => !file.Contains("/obj/", StringComparison.Ordinal) && !file.Contains("/bin/", StringComparison.Ordinal))
            .ToList();
    }

    /// <summary>Every <c>.cs</c> file under <c>src/</c>, as <see cref="ListUnderSrc"/> lists them, with its text.</summary>
    public static IReadOnlyList<(string Path, string Text)> ReadUnderSrc()
    {
        var src = FindSrcFolder();
        var files = ListUnderSrc();
        return files.Select(path => (path, ReadText(src, path))).ToList();
    }

    /// <summary>The text of every <c>.cs</c>, project and <c>.props</c> file under <c>src/</c>, build output left out: every name the code and the build use.</summary>
    public static IReadOnlyList<string> ReadCodeAndProjectsUnderSrc()
    {
        var src = FindSrcFolder();
        string[] patterns = ["*.cs", "*.csproj", "*.props"];
        return patterns
            .SelectMany(pattern => Directory.EnumerateFiles(src, pattern, SearchOption.AllDirectories))
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Select(File.ReadAllText)
            .ToList();
    }

    private static string ReadText(string src, string path)
    {
        var file = Path.Combine(src, path);
        return File.ReadAllText(file);
    }

    /// <summary>Whether <paramref name="path"/>, relative to <c>src/</c>, is a file.</summary>
    public static bool Exists(string path)
    {
        var src = FindSrcFolder();
        var file = Path.Combine(src, path);
        return File.Exists(file);
    }

    /// <summary>The folder that holds <c>PerformanceTester.sln</c>: <c>src/</c>.</summary>
    // The tests run from src/PerformanceTester.Architecture.Tests/bin/<configuration>/<framework>/: walk up to the
    // solution. Not [CallerFilePath], which a deterministic CI build may rewrite.
    public static string FindSrcFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!HoldsTheSolution(folder))
        {
            folder = folder.Parent ?? throw new InvalidOperationException($"No PerformanceTester.sln above {AppContext.BaseDirectory}.");
        }

        return folder.FullName;
    }

    private static bool HoldsTheSolution(DirectoryInfo folder)
    {
        var solution = Path.Combine(folder.FullName, "PerformanceTester.sln");
        return File.Exists(solution);
    }
}
