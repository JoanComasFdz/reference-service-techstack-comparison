namespace PerformanceTester.Architecture.Tests;

public sealed class SliceReferencesTests
{
    [Fact]
    public void EveryProductionProjectReferencesOnlyWhatTheSlicesRuleAllows()
    {
        var projects = ProjectFiles.UnderSrc();

        var references = SliceReferences.NotAllowed(projects);
        var listed = string.Join(Environment.NewLine, references);
        Assert.True(
            references.Count == 0,
            $"Data-collection slices use only Functional and Infrastructure, Setup and Reporting none of them, Orchestration composes them (docs/coding-guidelines/project-rules.md#slices):{Environment.NewLine}{listed}");
    }

    [Fact]
    public void ADataCollectionSliceMayReferenceFunctionalAndInfrastructure()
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

        var references = SliceReferences.NotAllowed(projects);
        Assert.Empty(references);
    }

    [Fact]
    public void ADataCollectionSliceReferencingAnotherIsListed()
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

        var references = SliceReferences.NotAllowed(projects);
        Assert.Equal(expected, references);
    }

    [Fact]
    public void ADataCollectionSliceReferencingSetupIsListed()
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

        var references = SliceReferences.NotAllowed(projects);
        Assert.Equal(expected, references);
    }

    [Fact]
    public void ReportingReferencingADataCollectionSliceIsListed()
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

        var references = SliceReferences.NotAllowed(projects);
        Assert.Equal(expected, references);
    }

    [Fact]
    public void AReferenceAgainstTheLayerDirectionIsListed()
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

        var references = SliceReferences.NotAllowed(projects);
        Assert.Equal(expected, references);
    }

    [Fact]
    public void ANewProjectWithoutAnAllowListEntryMayReferenceNothing()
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

        var references = SliceReferences.NotAllowed(projects);
        Assert.Equal(expected, references);
    }

    [Fact]
    public void ATestProjectIsNotCheckedByThisRule()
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

        var references = SliceReferences.NotAllowed(projects);
        Assert.Empty(references);
    }
}
