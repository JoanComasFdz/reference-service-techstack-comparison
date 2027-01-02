using System.Reflection;
using PerformanceTester.Functional;

namespace PerformanceTester.Orchestration.Profiles;

/// <summary>
/// Reads the reference service's profile, <c>reference-service.yaml</c>, which the build embeds in the assembly.
/// </summary>
internal static class ReferenceProfile
{
    private const string ResourceName = "PerformanceTester.Orchestration.Profiles.reference-service.yaml";

    /// <summary>The profile. A missing or invalid file is a broken build, so it throws.</summary>
    public static ServiceProfile Load()
    {
        using var stream = typeof(ReferenceProfile).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The embedded resource {ResourceName} is missing");
        using var reader = new StreamReader(stream);
        var yaml = reader.ReadToEnd();
        // ServiceProfileTests parse the same file: it is valid, or the build's tests fail. It has no service section,
        // so no path in it is resolved against its folder.
        return ServiceProfile.Parse(yaml, AppContext.BaseDirectory).OrThrow();
    }
}
