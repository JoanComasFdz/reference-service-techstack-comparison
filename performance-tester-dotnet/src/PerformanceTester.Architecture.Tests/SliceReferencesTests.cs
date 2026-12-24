namespace PerformanceTester.Architecture.Tests;

public sealed class SliceReferencesTests
{
    [Fact]
    public void EveryProductionProject_ReferencesOnlyWhatTheSlicesRuleAllows()
    {
        var projects = ProjectFiles.ReadUnderSrc();

        var references = SliceReferences.FindNotAllowed(projects);
        var listed = string.Join(Environment.NewLine, references);
        Assert.True(
            references.Count == 0,
            $"Data-collection slices use only Functional and Infrastructure, Setup and Reporting none of them, Orchestration composes them (docs/coding-guidelines/architecture.md#slices):{Environment.NewLine}{listed}");
    }

    [Fact]
    public void EveryProductionProject_SeesThroughOthersOnlyWhatTheSlicesRuleAllows()
    {
        var projects = ProjectFiles.ReadUnderSrc();

        var references = SliceReferences.FindSeenIndirectly(projects);
        var listed = string.Join(Environment.NewLine, references);
        Assert.True(
            references.Count == 0,
            $"These projects see, through a reference's own references, projects the Slices rule doesn't allow them; set <DisableTransitiveProjectReferences>true</DisableTransitiveProjectReferences> (docs/coding-guidelines/architecture.md#slices):{Environment.NewLine}{listed}");
    }

    /// <summary>A project file that references <paramref name="names"/>.</summary>
    private static string References(params string[] names)
    {
        var items = names.Select(name => $"    <ProjectReference Include=\"..\\{name}\\{name}.csproj\" />");
        var lines = string.Join(Environment.NewLine, items);
        return $"<Project Sdk=\"Microsoft.NET.Sdk\">{Environment.NewLine}  <ItemGroup>{Environment.NewLine}{lines}{Environment.NewLine}  </ItemGroup>{Environment.NewLine}</Project>";
    }

    public sealed class FindSeenIndirectly
    {
        [Fact]
        public void AProjectThatPassesReferencesOn_ShowsWhatItSeesThroughThem()
        {
            var cli = References("PerformanceTester.Orchestration");
            var orchestration = References("PerformanceTester.Setup", "PerformanceTester.Reporting");
            var setup = References("PerformanceTester.Infrastructure");
            IReadOnlyList<ProjectFile> projects =
            [
                new ProjectFile("PerformanceTester.Cli/PerformanceTester.Cli.csproj", cli),
                new ProjectFile("PerformanceTester.Orchestration/PerformanceTester.Orchestration.csproj", orchestration),
                new ProjectFile("PerformanceTester.Setup/PerformanceTester.Setup.csproj", setup),
            ];
            IReadOnlyList<string> expected = ["PerformanceTester.Cli → PerformanceTester.Setup"];

            var references = SliceReferences.FindSeenIndirectly(projects);
            Assert.Equal(expected, references);
        }

        [Fact]
        public void AProjectThatDisablesTransitiveReferences_SeesOnlyWhatItLists()
        {
            const string cli = """
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <DisableTransitiveProjectReferences>true</DisableTransitiveProjectReferences>
                  </PropertyGroup>
                  <ItemGroup>
                    <ProjectReference Include="..\PerformanceTester.Orchestration\PerformanceTester.Orchestration.csproj" />
                  </ItemGroup>
                </Project>
                """;
            var orchestration = References("PerformanceTester.Setup");
            IReadOnlyList<ProjectFile> projects =
            [
                new ProjectFile("PerformanceTester.Cli/PerformanceTester.Cli.csproj", cli),
                new ProjectFile("PerformanceTester.Orchestration/PerformanceTester.Orchestration.csproj", orchestration),
            ];

            var references = SliceReferences.FindSeenIndirectly(projects);
            Assert.Empty(references);
        }
    }

    public sealed class FindNotAllowed
    {
        [Fact]
        public void ADataCollectionSliceReferencingFunctionalAndInfrastructure_IsNotListed()
        {
            const string xml = """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <ProjectReference Include="..\PerformanceTester.Functional\PerformanceTester.Functional.csproj" />
                    <ProjectReference Include="../PerformanceTester.Infrastructure/PerformanceTester.Infrastructure.csproj" />
                  </ItemGroup>
                </Project>
                """;
            IReadOnlyList<ProjectFile> projects =
            [
                new ProjectFile("PerformanceTester.EventConsuming/PerformanceTester.EventConsuming.csproj", xml),
            ];

            var references = SliceReferences.FindNotAllowed(projects);
            Assert.Empty(references);
        }

        [Fact]
        public void ADataCollectionSliceReferencingAnother_IsListed()
        {
            const string xml = """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <ProjectReference Include="..\PerformanceTester.Infrastructure\PerformanceTester.Infrastructure.csproj" />
                    <ProjectReference Include="..\PerformanceTester.EventPublishing\PerformanceTester.EventPublishing.csproj" />
                  </ItemGroup>
                </Project>
                """;
            IReadOnlyList<ProjectFile> projects =
            [
                new ProjectFile("PerformanceTester.EventConsuming/PerformanceTester.EventConsuming.csproj", xml),
            ];
            IReadOnlyList<string> expected = ["PerformanceTester.EventConsuming → PerformanceTester.EventPublishing"];

            var references = SliceReferences.FindNotAllowed(projects);
            Assert.Equal(expected, references);
        }

        [Fact]
        public void ADataCollectionSliceReferencingSetup_IsListed()
        {
            const string xml = """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <ProjectReference Include="..\PerformanceTester.Infrastructure\PerformanceTester.Infrastructure.csproj" />
                    <ProjectReference Include="..\PerformanceTester.Setup\PerformanceTester.Setup.csproj" />
                  </ItemGroup>
                </Project>
                """;
            IReadOnlyList<ProjectFile> projects =
            [
                new ProjectFile("PerformanceTester.ProcessMonitoring/PerformanceTester.ProcessMonitoring.csproj", xml),
            ];
            IReadOnlyList<string> expected = ["PerformanceTester.ProcessMonitoring → PerformanceTester.Setup"];

            var references = SliceReferences.FindNotAllowed(projects);
            Assert.Equal(expected, references);
        }

        [Fact]
        public void ReportingReferencingADataCollectionSlice_IsListed()
        {
            const string xml = """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <ProjectReference Include="..\PerformanceTester.Infrastructure\PerformanceTester.Infrastructure.csproj" />
                    <ProjectReference Include="..\PerformanceTester.DockerMonitoring\PerformanceTester.DockerMonitoring.csproj" />
                  </ItemGroup>
                </Project>
                """;
            IReadOnlyList<ProjectFile> projects =
            [
                new ProjectFile("PerformanceTester.Reporting/PerformanceTester.Reporting.csproj", xml),
            ];
            IReadOnlyList<string> expected = ["PerformanceTester.Reporting → PerformanceTester.DockerMonitoring"];

            var references = SliceReferences.FindNotAllowed(projects);
            Assert.Equal(expected, references);
        }

        [Fact]
        public void AReferenceAgainstTheLayerDirection_IsListed()
        {
            const string xml = """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <ProjectReference Include="..\PerformanceTester.Orchestration\PerformanceTester.Orchestration.csproj" />
                  </ItemGroup>
                </Project>
                """;
            IReadOnlyList<ProjectFile> projects =
            [
                new ProjectFile("PerformanceTester.Infrastructure/PerformanceTester.Infrastructure.csproj", xml),
            ];
            IReadOnlyList<string> expected = ["PerformanceTester.Infrastructure → PerformanceTester.Orchestration"];

            var references = SliceReferences.FindNotAllowed(projects);
            Assert.Equal(expected, references);
        }

        [Fact]
        public void ANewProjectWithoutAnAllowListEntry_MayReferenceNothing()
        {
            const string xml = """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <ProjectReference Include="..\PerformanceTester.Functional\PerformanceTester.Functional.csproj" />
                  </ItemGroup>
                </Project>
                """;
            IReadOnlyList<ProjectFile> projects = [new ProjectFile("PerformanceTester.Newcomer/PerformanceTester.Newcomer.csproj", xml)];
            IReadOnlyList<string> expected = ["PerformanceTester.Newcomer → PerformanceTester.Functional"];

            var references = SliceReferences.FindNotAllowed(projects);
            Assert.Equal(expected, references);
        }

        [Fact]
        public void ATestProject_IsNotChecked()
        {
            const string xml = """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <ProjectReference Include="..\PerformanceTester.EventPublishing\PerformanceTester.EventPublishing.csproj" />
                  </ItemGroup>
                </Project>
                """;
            IReadOnlyList<ProjectFile> projects =
            [
                new ProjectFile("PerformanceTester.EventConsuming.IntegrationTests/PerformanceTester.EventConsuming.IntegrationTests.csproj", xml),
            ];

            var references = SliceReferences.FindNotAllowed(projects);
            Assert.Empty(references);
        }
    }
}
