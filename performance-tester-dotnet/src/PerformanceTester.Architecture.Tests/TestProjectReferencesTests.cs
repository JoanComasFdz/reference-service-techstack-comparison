namespace PerformanceTester.Architecture.Tests;

public sealed class TestProjectReferencesTests
{
    [Fact]
    public void EveryTestProject_ReferencesNoOtherTestProject()
    {
        var projects = ProjectFiles.ReadUnderSrc();

        var references = TestProjectReferences.FindBetweenTestProjects(projects);
        var listed = string.Join(Environment.NewLine, references);
        Assert.True(
            references.Count == 0,
            $"Reference the production project or a shared test helper (PerformanceTester.IntegrationTesting, PerformanceTester.Testing) instead:{Environment.NewLine}{listed}");
    }

    public sealed class FindBetweenTestProjects
    {
        [Fact]
        public void ATestProjectReferencingProductionProjectsAndTheTestHelpers_IsNotListed()
        {
            const string xml = """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <ProjectReference Include="..\PerformanceTester.Reporting\PerformanceTester.Reporting.csproj" />
                    <ProjectReference Include="..\PerformanceTester.IntegrationTesting\PerformanceTester.IntegrationTesting.csproj" />
                    <ProjectReference Include="../PerformanceTester.Testing/PerformanceTester.Testing.csproj" />
                  </ItemGroup>
                </Project>
                """;
            IReadOnlyList<ProjectFile> projects =
            [
                new ProjectFile("PerformanceTester.Reporting.Tests/PerformanceTester.Reporting.Tests.csproj", xml),
            ];

            var references = TestProjectReferences.FindBetweenTestProjects(projects);
            Assert.Empty(references);
        }

        [Fact]
        public void ATestProjectReferencingAnotherTestProject_IsListed()
        {
            const string xml = """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <ProjectReference Include="..\PerformanceTester.Orchestration\PerformanceTester.Orchestration.csproj" />
                    <ProjectReference Include="..\PerformanceTester.EventPublishing.IntegrationTests\PerformanceTester.EventPublishing.IntegrationTests.csproj" />
                    <ProjectReference Include="../PerformanceTester.Cli.E2E/PerformanceTester.Cli.E2E.csproj" />
                  </ItemGroup>
                </Project>
                """;
            IReadOnlyList<ProjectFile> projects =
            [
                new ProjectFile("PerformanceTester.Orchestration.Tests/PerformanceTester.Orchestration.Tests.csproj", xml),
            ];
            IReadOnlyList<string> expected =
            [
                "PerformanceTester.Orchestration.Tests → PerformanceTester.EventPublishing.IntegrationTests",
                "PerformanceTester.Orchestration.Tests → PerformanceTester.Cli.E2E",
            ];

            var references = TestProjectReferences.FindBetweenTestProjects(projects);
            Assert.Equal(expected, references);
        }

        [Fact]
        public void AProductionProject_IsNotChecked()
        {
            const string xml = """
                <Project Sdk="Microsoft.NET.Sdk">
                  <ItemGroup>
                    <ProjectReference Include="..\PerformanceTester.Reporting.Tests\PerformanceTester.Reporting.Tests.csproj" />
                  </ItemGroup>
                </Project>
                """;
            IReadOnlyList<ProjectFile> projects = [new ProjectFile("PerformanceTester.Reporting/PerformanceTester.Reporting.csproj", xml)];

            var references = TestProjectReferences.FindBetweenTestProjects(projects);
            Assert.Empty(references);
        }
    }
}
