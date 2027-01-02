using System.Reflection;
using PerformanceTester.Functional;

namespace PerformanceTester.Orchestration.Profiles;

/// <summary>
/// Reads the reference service's profile, <c>reference-service.json</c>, which the build embeds in the assembly.
/// </summary>
internal static class ReferenceProfile
{
    private const string ResourceName = "PerformanceTester.Orchestration.Profiles.reference-service.json";

    /// <summary>The profile. A missing or invalid file is a broken build, so it throws.</summary>
    public static ServiceProfile Load()
    {
        using var stream = typeof(ReferenceProfile).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The embedded resource {ResourceName} is missing");
        using var reader = new StreamReader(stream);
        var json = reader.ReadToEnd();
        // ReferenceProfileTests parse the same file: it is valid, or the build's tests fail.
        return ServiceProfile.Parse(json).OrThrow();
    }
}
