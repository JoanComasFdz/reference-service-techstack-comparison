namespace PerformanceTester.Architecture.Tests;

public sealed class KernelPackagesTests
{
    [Fact]
    public void TheSharedKernelReferencesNoPackage()
    {
        var projects = ProjectFiles.UnderSrc();

        var packages = KernelPackages.Referenced(projects);
        var listed = string.Join(", ", packages);
        Assert.True(
            packages.Count == 0,
            $"Infrastructure is the shared kernel and references no package (docs/coding-guidelines/project-rules.md#slices): {listed}");
    }

    [Fact]
    public void APackageInTheKernelIsListed()
    {
        const string xml = """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <PackageReference Include="Npgsql" Version="11.0.0" />
              </ItemGroup>
            </Project>
            """;
        IReadOnlyList<ProjectFile> projects =
        [
            new ProjectFile("PerformanceTester.Infrastructure/PerformanceTester.Infrastructure.csproj", xml),
        ];
        IReadOnlyList<string> expected = ["Npgsql"];

        var packages = KernelPackages.Referenced(projects);
        Assert.Equal(expected, packages);
    }

    [Fact]
    public void APackageInASliceIsNotListed()
    {
        const string xml = """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <PackageReference Include="Npgsql" Version="11.0.0" />
              </ItemGroup>
            </Project>
            """;
        IReadOnlyList<ProjectFile> projects = [new ProjectFile("PerformanceTester.Setup/PerformanceTester.Setup.csproj", xml)];

        var packages = KernelPackages.Referenced(projects);
        Assert.Empty(packages);
    }
}
