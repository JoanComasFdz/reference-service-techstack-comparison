namespace PerformanceTester.Orchestration.Tests;

/// <summary>
/// The profiles of the repository's implementations, <c>implementations/*/performance-profile.yaml</c> and the native
/// builds' <c>performance-profile-native.yaml</c>.
/// </summary>
internal static class ImplementationProfiles
{
    /// <summary>Every implementation's profile, found from the test's folder up to the repository's root.</summary>
    public static IReadOnlyList<string> Find()
    {
        var root = FindRepositoryRoot(AppContext.BaseDirectory);
        var implementations = Path.Combine(root, "implementations");
        return Directory.EnumerateFiles(implementations, "performance-profile*.yaml", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    private static string FindRepositoryRoot(string folder)
    {
        var implementations = Path.Combine(folder, "implementations");
        if (Directory.Exists(implementations))
        {
            return folder;
        }

        var parent = Directory.GetParent(folder)
            ?? throw new InvalidOperationException("The tests don't run inside the repository: no implementations folder above them");
        return FindRepositoryRoot(parent.FullName);
    }
}
