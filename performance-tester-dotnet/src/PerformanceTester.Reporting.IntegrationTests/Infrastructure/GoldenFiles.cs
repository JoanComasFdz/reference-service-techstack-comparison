using System.Text.RegularExpressions;

namespace PerformanceTester.Reporting.IntegrationTests.Infrastructure;

/// <summary>
/// The checked-in files a test's output must match, in <c>GoldenFiles/{name}/</c>. Set <c>UPDATE_GOLDEN_FILES=1</c>
/// to write the output over them instead, then review the diff before committing it.
/// </summary>
internal static partial class GoldenFiles
{
    private const string FolderName = "GoldenFiles";
    private const string ProjectFile = "PerformanceTester.Reporting.IntegrationTests.csproj";

    /// <summary>Whether this run writes the golden files instead of checking against them.</summary>
    public static bool Updating => Environment.GetEnvironmentVariable("UPDATE_GOLDEN_FILES") == "1";

    /// <summary>
    /// Asserts that <paramref name="actualDirectory"/> holds the files of <c>GoldenFiles/{name}/</c>, no more, and that
    /// each has the same text once normalised (<see cref="Normalise"/>). When updating, copies them there instead.
    /// </summary>
    public static void AssertMatch(string name, string actualDirectory)
    {
        var actual = Read(actualDirectory);
        if (Updating)
        {
            Write(name, actual);
            return;
        }

        var goldenDirectory = Path.Combine(AppContext.BaseDirectory, FolderName, name);
        var expected = Read(goldenDirectory);
        var expectedNames = expected.Keys.Order();
        var actualNames = actual.Keys.Order();
        Assert.Equal(expectedNames, actualNames);
        Assert.All(expected, file => Assert.Equal(file.Value, actual[file.Key]));
    }

    /// <summary>
    /// The text with what depends on the machine or the moment taken out: line endings become <c>\n</c>, and the
    /// comparison's generation time and .NET version become placeholders.
    /// </summary>
    public static string Normalise(string text)
    {
        var lineFeeds = text.ReplaceLineEndings("\n");
        var generated = GeneratedLine().Replace(lineFeeds, "**Generated:** {generated}");
        return DotNetVersionLine().Replace(generated, "- **.NET Version:** {dotnet version}");
    }

    // Each file's normalised text, by file name.
    private static Dictionary<string, string> Read(string directory)
    {
        var paths = Directory.GetFiles(directory);
        return paths.ToDictionary(path => Path.GetFileName(path), ReadNormalised);
    }

    private static string ReadNormalised(string path)
    {
        var text = File.ReadAllText(path);
        return Normalise(text);
    }

    private static void Write(string name, IReadOnlyDictionary<string, string> files)
    {
        var projectDirectory = FindProjectDirectory();
        var goldenDirectory = Path.Combine(projectDirectory, FolderName, name);
        if (Directory.Exists(goldenDirectory))
        {
            Directory.Delete(goldenDirectory, recursive: true);
        }

        Directory.CreateDirectory(goldenDirectory);
        foreach (var file in files)
        {
            var path = Path.Combine(goldenDirectory, file.Key);
            File.WriteAllText(path, file.Value);
        }
    }

    // The source project, above bin/{configuration}/{framework}/.
    private static string FindProjectDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists($"{directory.FullName}/{ProjectFile}"))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException($"{ProjectFile} not found above {AppContext.BaseDirectory}");
    }

    [GeneratedRegex(@"^\*\*Generated:\*\* .*$", RegexOptions.Multiline)]
    private static partial Regex GeneratedLine();

    [GeneratedRegex(@"^- \*\*\.NET Version:\*\* .*$", RegexOptions.Multiline)]
    private static partial Regex DotNetVersionLine();
}
