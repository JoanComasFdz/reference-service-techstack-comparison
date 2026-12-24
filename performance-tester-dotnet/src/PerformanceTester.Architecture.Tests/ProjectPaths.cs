using System.Xml.Linq;

namespace PerformanceTester.Architecture.Tests;

/// <summary>What the reference rules read from a project's path: its name, and whether it is a test project.</summary>
public static class ProjectPaths
{
    private static readonly string[] TestProjectSuffixes = [".IntegrationTests", ".Tests", ".E2E"];

    /// <summary>The path a <c>ProjectReference</c> includes, with '/'.</summary>
    public static string ReadInclude(XElement reference)
    {
        var include = (string?)reference.Attribute("Include") ?? string.Empty;
        return include.Replace('\\', '/');
    }

    /// <summary>Whether the project at <paramref name="path"/> is a test project.</summary>
    public static bool IsTestProject(string path)
    {
        var name = ToProjectName(path);
        return TestProjectSuffixes.Any(suffix => name.EndsWith(suffix, StringComparison.Ordinal));
    }

    /// <summary>"../PerformanceTester.Functional/PerformanceTester.Functional.csproj" → "PerformanceTester.Functional".</summary>
    public static string ToProjectName(string path) => Path.GetFileNameWithoutExtension(path);
}
