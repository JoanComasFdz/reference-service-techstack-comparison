using System.Xml.Linq;

namespace PerformanceTester.Architecture.Tests;

/// <summary>
/// Warnings fail the build: <c>src/Directory.Build.props</c> sets <c>TreatWarningsAsErrors</c> once, for every project.
/// A project file sets no warning property of its own, which could turn a warning off or let it through; a warning is
/// fixed in the code.
/// </summary>
public static class WarningSettings
{
    private static readonly string[] WarningProperties = ["NoWarn", "TreatWarningsAsErrors", "WarningsAsErrors", "WarningsNotAsErrors"];

    /// <summary>Each warning property a project file sets, as <c>"Project/Project.csproj: NoWarn"</c>.</summary>
    public static IReadOnlyList<string> FindSetInProjectFiles(IReadOnlyList<ProjectFile> projects)
    {
        return projects.SelectMany(ReadWarningProperties).ToList();
    }

    private static IEnumerable<string> ReadWarningProperties(ProjectFile project)
    {
        var document = XDocument.Parse(project.Xml);
        var properties = document.Descendants()
            .Select(element => element.Name.LocalName)
            .Where(IsWarningProperty)
            .Distinct();
        return properties.Select(property => $"{project.RelativePath}: {property}");
    }

    private static bool IsWarningProperty(string name) => WarningProperties.Contains(name, StringComparer.Ordinal);
}
