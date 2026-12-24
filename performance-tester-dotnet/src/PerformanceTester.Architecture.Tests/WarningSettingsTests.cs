namespace PerformanceTester.Architecture.Tests;

public sealed class WarningSettingsTests
{
    private const string Plain = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net11.0</TargetFramework>
          </PropertyGroup>
        </Project>
        """;

    [Fact]
    public void EveryProjectFile_SetsNoWarningProperty()
    {
        var projects = ProjectFiles.ReadUnderSrc();

        var set = WarningSettings.FindSetInProjectFiles(projects);
        var listed = string.Join(Environment.NewLine, set);
        Assert.True(
            set.Count == 0,
            $"Fix the warning in the code; warnings as errors are set once, in src/Directory.Build.props:{Environment.NewLine}{listed}");
    }

    public sealed class FindSetInProjectFiles
    {
        [Fact]
        public void AProjectFileWithoutWarningProperties_IsNotListed()
        {
            IReadOnlyList<ProjectFile> projects = [new ProjectFile("A/A.csproj", Plain)];

            var set = WarningSettings.FindSetInProjectFiles(projects);
            Assert.Empty(set);
        }

        [Fact]
        public void AProjectFileThatTurnsAWarningOff_IsListed()
        {
            const string xml = """
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <NoWarn>$(NoWarn);CS1591</NoWarn>
                  </PropertyGroup>
                </Project>
                """;
            IReadOnlyList<ProjectFile> projects = [new ProjectFile("A/A.csproj", xml), new ProjectFile("B/B.csproj", Plain)];
            IReadOnlyList<string> expected = ["A/A.csproj: NoWarn"];

            var set = WarningSettings.FindSetInProjectFiles(projects);
            Assert.Equal(expected, set);
        }

        [Fact]
        public void AProjectFileThatSetsTreatWarningsAsErrorsItself_IsListed()
        {
            const string xml = """
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <TreatWarningsAsErrors>false</TreatWarningsAsErrors>
                    <WarningsNotAsErrors>CS0618</WarningsNotAsErrors>
                  </PropertyGroup>
                </Project>
                """;
            IReadOnlyList<ProjectFile> projects = [new ProjectFile("A/A.csproj", xml)];
            IReadOnlyList<string> expected = ["A/A.csproj: TreatWarningsAsErrors", "A/A.csproj: WarningsNotAsErrors"];

            var set = WarningSettings.FindSetInProjectFiles(projects);
            Assert.Equal(expected, set);
        }

        [Fact]
        public void AWarningPropertyInAComment_IsNotListed()
        {
            const string xml = """
                <Project Sdk="Microsoft.NET.Sdk">
                  <!-- <NoWarn>CS1591</NoWarn> -->
                </Project>
                """;
            IReadOnlyList<ProjectFile> projects = [new ProjectFile("A/A.csproj", xml)];

            var set = WarningSettings.FindSetInProjectFiles(projects);
            Assert.Empty(set);
        }
    }
}
