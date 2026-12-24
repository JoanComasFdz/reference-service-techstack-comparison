using System.Xml.Linq;

namespace PerformanceTester.Architecture.Tests;

/// <summary>
/// A test project references production projects and the shared test helpers (<c>PerformanceTester.IntegrationTesting</c>,
/// <c>PerformanceTester.Testing</c>), never another test project: a test that needs another slice registers it in its
/// own host.
/// </summary>
public static class TestProjectReferences
{
    /// <summary>Each reference from a test project to another test project, as <c>"Referencing → Referenced"</c>.</summary>
    public static IReadOnlyList<string> FindBetweenTestProjects(IReadOnlyList<ProjectFile> projects)
    {
        var testProjects = projects.Where(project => ProjectPaths.IsTestProject(project.RelativePath));
        return testProjects.SelectMany(FindTestProjectsReferencedBy).ToList();
    }

    private static IEnumerable<string> FindTestProjectsReferencedBy(ProjectFile project)
    {
        var name = ProjectPaths.ToProjectName(project.RelativePath);
        var document = XDocument.Parse(project.Xml);
        var referenced = document.Descendants()
            .Where(element => element.Name.LocalName == "ProjectReference")
            .Select(ProjectPaths.ReadInclude)
            .Where(ProjectPaths.IsTestProject)
            .Select(ProjectPaths.ToProjectName);
        return referenced.Select(reference => $"{name} → {reference}");
    }
}
