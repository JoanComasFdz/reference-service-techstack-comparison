using System.Xml.Linq;

namespace PerformanceTester.Architecture.Tests;

/// <summary>
/// Which production project may reference which, from the Slices rule in <c>docs/coding-guidelines/project-rules.md</c>:
/// the data-collection slices never reference each other and use only <c>Functional</c> and <c>Infrastructure</c> (the
/// shared kernel); Setup and Reporting reference none of them; Orchestration composes every slice; the CLI hosts
/// Orchestration.
/// Test projects are checked by <see cref="TestProjectReferences"/>.
/// </summary>
public static class SliceReferences
{
    private const string Functional = "PerformanceTester.Functional";
    private const string Infrastructure = "PerformanceTester.Infrastructure";
    private const string Setup = "PerformanceTester.Setup";
    private const string Reporting = "PerformanceTester.Reporting";
    private const string Orchestration = "PerformanceTester.Orchestration";

    private static readonly string[] DataCollectionSlices =
    [
        "PerformanceTester.ApiLoadTesting",
        "PerformanceTester.DockerMonitoring",
        "PerformanceTester.EventConsuming",
        "PerformanceTester.EventPublishing",
        "PerformanceTester.ProcessMonitoring",
        "PerformanceTester.SystemMonitoring",
    ];

    private static readonly string[] TestProjectSuffixes = [".IntegrationTests", ".Tests", ".E2E"];

    /// <summary>The production projects each production project may reference. A project missing here may reference none.</summary>
    public static IReadOnlyDictionary<string, IReadOnlySet<string>> Allowed { get; } = BuildAllowed();

    /// <summary>
    /// Each reference from a production project that <see cref="Allowed"/> does not list, as <c>"Referencing → Referenced"</c>.
    /// </summary>
    public static IReadOnlyList<string> NotAllowed(IReadOnlyList<ProjectFile> projects)
    {
        var productionProjects = projects.Where(project => !IsTestProject(project.RelativePath));
        return productionProjects.SelectMany(NotAllowedReferencesOf).ToList();
    }

    private static Dictionary<string, IReadOnlySet<string>> BuildAllowed()
    {
        string[] composedByOrchestration = [Functional, Infrastructure, Setup, Reporting, .. DataCollectionSlices];
        var allowed = new Dictionary<string, IReadOnlySet<string>>
        {
            [Infrastructure] = new HashSet<string> { Functional },
            [Setup] = new HashSet<string> { Functional, Infrastructure },
            [Reporting] = new HashSet<string> { Functional, Infrastructure },
            [Orchestration] = new HashSet<string>(composedByOrchestration),
            ["PerformanceTester.Cli"] = new HashSet<string> { Functional, Orchestration, Reporting },
        };
        foreach (var slice in DataCollectionSlices)
        {
            allowed[slice] = new HashSet<string> { Functional, Infrastructure };
        }

        return allowed;
    }

    private static IEnumerable<string> NotAllowedReferencesOf(ProjectFile project)
    {
        var name = ProjectName(project.RelativePath);
        var allowed = Allowed.GetValueOrDefault(name) ?? new HashSet<string>();
        var document = XDocument.Parse(project.Xml);
        var referenced = document.Descendants()
            .Where(element => element.Name.LocalName == "ProjectReference")
            .Select(Included)
            .Select(ProjectName);
        return referenced
            .Where(reference => !allowed.Contains(reference))
            .Select(reference => $"{name} → {reference}");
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

    // "../PerformanceTester.Functional/PerformanceTester.Functional.csproj" → "PerformanceTester.Functional".
    private static string ProjectName(string path) => Path.GetFileNameWithoutExtension(path);
}
