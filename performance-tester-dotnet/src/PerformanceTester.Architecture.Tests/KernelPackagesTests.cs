namespace PerformanceTester.Architecture.Tests;

public sealed class KernelPackagesTests
{
    [Fact]
    public void TheSharedKernel_ReferencesNoPackage()
    {
        var projects = ProjectFiles.ReadUnderSrc();

        var packages = KernelPackages.FindReferenced(projects);
        var listed = string.Join(", ", packages);
        Assert.True(
            packages.Count == 0,
            $"Infrastructure is the shared kernel and references no package (docs/coding-guidelines/architecture.md#slices): {listed}");
    }

    public sealed class FindReferenced
    {
        [Fact]
        public void APackageInTheKernel_IsListed()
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

            var packages = KernelPackages.FindReferenced(projects);
            Assert.Equal(expected, packages);
        }

        [Fact]
        public void APackageInASlice_IsNotListed()
        {
            const string xml = """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <PackageReference Include="Npgsql" Version="11.0.0" />
                  </ItemGroup>
                </Project>
                """;
            IReadOnlyList<ProjectFile> projects = [new ProjectFile("PerformanceTester.Setup/PerformanceTester.Setup.csproj", xml)];

            var packages = KernelPackages.FindReferenced(projects);
            Assert.Empty(packages);
        }
    }
}
