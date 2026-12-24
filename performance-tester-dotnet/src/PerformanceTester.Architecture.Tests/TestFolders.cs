namespace PerformanceTester.Architecture.Tests;

/// <summary>
/// Where a test file belongs: in the folder that mirrors the type it tests (architecture.md, Files and folders: "Test projects
/// mirror the folders"). Paths are relative to <c>src/</c> and use '/'.
/// </summary>
public static class TestFolders
{
    // Longest first: "X.IntegrationTests" also ends with "Tests".
    private static readonly string[] TestProjectSuffixes = [".IntegrationTests", ".Tests"];

    /// <summary>
    /// The test files (<c>Project.Tests/Folder/TypeTests.cs</c>) whose type has a file in the project they test
    /// (<c>Project/OtherFolder/Type.cs</c>), but in another folder. A test named after no type of that project (a
    /// scenario, a workflow) is left alone.
    /// </summary>
    public static IReadOnlyList<string> FindMisplaced(IReadOnlyList<string> files)
    {
        var sourceFolders = files.Where(IsSource).ToLookup(ToSourceKey, ToFolder);
        return files.Where(IsTest).Where(test => IsMisplaced(test, sourceFolders)).ToList();
    }

    private static bool IsMisplaced(string test, ILookup<(string Project, string Type), string> sourceFolders)
    {
        var tested = ToTestedKey(test);
        var folders = sourceFolders[tested].ToList();
        var folder = ToFolder(test);
        return folders.Count > 0 && !folders.Contains(folder);
    }

    private static bool IsTest(string file)
    {
        var project = ToProject(file);
        return IsTestProject(project) && file.EndsWith("Tests.cs", StringComparison.Ordinal);
    }

    private static bool IsSource(string file)
    {
        var project = ToProject(file);
        return !IsTestProject(project);
    }

    private static bool IsTestProject(string project) =>
        TestProjectSuffixes.Any(suffix => project.EndsWith(suffix, StringComparison.Ordinal));

    // "PerformanceTester.Reporting/Files/ReportFiles.cs" → ("PerformanceTester.Reporting", "ReportFiles").
    private static (string Project, string Type) ToSourceKey(string source)
    {
        var project = ToProject(source);
        var type = Path.GetFileNameWithoutExtension(source);
        return (project, type);
    }

    // "PerformanceTester.Reporting.Tests/Files/ReportFilesTests.cs" → ("PerformanceTester.Reporting", "ReportFiles").
    private static (string Project, string Type) ToTestedKey(string test)
    {
        var testProject = ToProject(test);
        var suffix = TestProjectSuffixes.First(suffix => testProject.EndsWith(suffix, StringComparison.Ordinal));
        var project = testProject[..^suffix.Length];
        var testName = Path.GetFileNameWithoutExtension(test);
        var type = testName[..^"Tests".Length];
        return (project, type);
    }

    private static string ToProject(string file) => file[..file.IndexOf('/')];

    // "Project/Files/Iso8601DateTimeConverter.cs" → "Files"; "Project/Root.cs" → "".
    private static string ToFolder(string file)
    {
        var start = file.IndexOf('/') + 1;
        var end = file.LastIndexOf('/');
        return end < start ? string.Empty : file[start..end];
    }
}
