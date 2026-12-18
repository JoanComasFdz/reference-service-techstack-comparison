using System.Xml.Linq;

namespace PerformanceTester.Architecture.Tests;

/// <summary>
/// A test project references production projects and the shared test helpers (<c>PerformanceTester.IntegrationTesting</c>,
/// <c>PerformanceTester.Testing</c>), never another test project: a test that needs another slice registers it in its
/// own host.
/// </summary>
public static class TestProjectReferences
{
    private static readonly string[] TestProjectSuffixes = [".IntegrationTests", ".Tests", ".E2E"];

    /// <summary>Each reference from a test project to another test project, as <c>"Referencing → Referenced"</c>.</summary>
    public static IReadOnlyList<string> BetweenTestProjects(IReadOnlyList<ProjectFile> projects)
    {
        var testProjects = projects.Where(project => IsTestProject(project.RelativePath));
        return testProjects.SelectMany(TestProjectsReferencedBy).ToList();
    }

    private static IEnumerable<string> TestProjectsReferencedBy(ProjectFile project)
    {
        var name = ProjectName(project.RelativePath);
        var document = XDocument.Parse(project.Xml);
        var referenced = document.Descendants()
            .Where(element => element.Name.LocalName == "ProjectReference")
            .Select(Included)
            .Where(IsTestProject)
            .Select(ProjectName);
        return referenced.Select(reference => $"{name} → {reference}");
    }

    private static string Included(XElement reference)
    {
        var include = (string?)reference.Attribute("Include") ?? string.Empty;
        return include.Replace('\\', '/');
    }

    private static bool IsTestProject(string path)
    {
        var name = ProjectName(path);
        return TestProjectSuffixes.Any(suffix => name.EndsWith(suffix, StringComparison.Ordinal));
    }

    // "../PerformanceTester.Testing/PerformanceTester.Testing.csproj" → "PerformanceTester.Testing".
    private static string ProjectName(string path) => Path.GetFileNameWithoutExtension(path);
}
