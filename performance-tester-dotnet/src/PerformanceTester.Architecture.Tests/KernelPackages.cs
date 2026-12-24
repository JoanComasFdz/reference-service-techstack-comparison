using System.Xml.Linq;

namespace PerformanceTester.Architecture.Tests;

/// <summary>
/// <c>PerformanceTester.Infrastructure</c> is the shared kernel every slice references (value objects,
/// <c>CommandRunner</c>, <c>ControlCharacters</c>), so it references no package: a driver or a client in it would reach
/// every slice. The code that needs PostgreSQL or RabbitMQ lives in the slice that uses it (Setup, EventConsuming,
/// EventPublishing).
/// </summary>
public static class KernelPackages
{
    private const string Kernel = "PerformanceTester.Infrastructure";

    /// <summary>Each package the kernel's project file references.</summary>
    public static IReadOnlyList<string> FindReferenced(IReadOnlyList<ProjectFile> projects)
    {
        var kernel = projects.Where(project => Path.GetFileNameWithoutExtension(project.RelativePath) == Kernel);
        return kernel.SelectMany(ReadPackages).ToList();
    }

    private static IEnumerable<string> ReadPackages(ProjectFile project)
    {
        var document = XDocument.Parse(project.Xml);
        return document.Descendants()
            .Where(element => element.Name.LocalName == "PackageReference")
            .Select(reference => (string?)reference.Attribute("Include") ?? string.Empty);
    }
}
