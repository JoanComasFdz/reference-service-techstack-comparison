namespace PerformanceTester.Architecture.Tests;

public sealed class DocReferencesTests
{
    [Fact]
    public void TheTestersDocs_NameOnlySourceFilesThatExist()
    {
        var docs = DocFiles.ReadUnderTester();
        var sourceFiles = SourceFiles.ListUnderSrc();

        var missing = DocReferences.FindMissing(docs, sourceFiles);
        var listed = string.Join(Environment.NewLine, missing);
        Assert.True(
            missing.Count == 0,
            $"These documents name a file that isn't under src/: fix the name, or drop it from the document:{Environment.NewLine}{listed}");
    }

    public sealed class FindMissing
    {
        [Fact]
        public void ANameWithFolders_MatchesTheEndOfAPath()
        {
            IReadOnlyList<DocFile> docs =
            [
                new DocFile("src/PerformanceTester.Setup/README.md", "See `Queues/ManagementApi.cs:60` and [Program](../PerformanceTester.Cli/Program.cs)."),
            ];
            IReadOnlyList<string> sourceFiles = ["PerformanceTester.Setup/Queues/ManagementApi.cs", "PerformanceTester.Cli/Program.cs"];

            var missing = DocReferences.FindMissing(docs, sourceFiles);
            Assert.Empty(missing);
        }

        [Fact]
        public void ABareNameOutsideAProject_MatchesAFileInAnyFolder()
        {
            IReadOnlyList<DocFile> docs = [new DocFile("docs/testing.md", "`Orchestrator.cs` runs the phases.")];
            IReadOnlyList<string> sourceFiles = ["PerformanceTester.Orchestration/Orchestrator.cs"];

            var missing = DocReferences.FindMissing(docs, sourceFiles);
            Assert.Empty(missing);
        }

        [Fact]
        public void ABareNameInAProjectsDoc_IsLookedUpInThatProjectAndItsTests()
        {
            IReadOnlyList<DocFile> docs =
            [
                new DocFile("src/PerformanceTester.Cli/README.md", "`Program.cs`, `RunTests.cs` and `Durations.cs`."),
            ];
            IReadOnlyList<string> sourceFiles =
            [
                "PerformanceTester.Cli/Program.cs",
                "PerformanceTester.Cli.E2E/Scenarios/TestCommand/Run/RunTests.cs",
                "PerformanceTester.Analyzers/Arguments/Durations.cs",
            ];
            IReadOnlyList<string> expected = ["src/PerformanceTester.Cli/README.md: Durations.cs"];

            var missing = DocReferences.FindMissing(docs, sourceFiles);
            Assert.Equal(expected, missing);
        }

        [Fact]
        public void ANameWithItsProject_MatchesAFileOfThatProject()
        {
            IReadOnlyList<DocFile> docs =
            [
                new DocFile("src/PerformanceTester.EventConsuming/how-it-works.html", "<code>PerformanceTester.Infrastructure/Messaging/ChannelConnection.cs</code>"),
            ];
            IReadOnlyList<string> sourceFiles = ["PerformanceTester.Infrastructure/Messaging/ChannelConnection.cs"];

            var missing = DocReferences.FindMissing(docs, sourceFiles);
            Assert.Empty(missing);
        }

        [Fact]
        public void ANameOfAFileThatIsGone_IsListed()
        {
            IReadOnlyList<DocFile> docs =
            [
                new DocFile("src/PerformanceTester.Orchestration/how-it-works.html", "<code>PhaseWindow.cs</code> and <code>Phases/Old.cs</code>"),
            ];
            IReadOnlyList<string> sourceFiles = ["PerformanceTester.Orchestration/Orchestrator.cs", "PerformanceTester.Reporting/Old.cs"];
            IReadOnlyList<string> expected =
            [
                "src/PerformanceTester.Orchestration/how-it-works.html: PhaseWindow.cs",
                "src/PerformanceTester.Orchestration/how-it-works.html: Phases/Old.cs",
            ];

            var missing = DocReferences.FindMissing(docs, sourceFiles);
            Assert.Equal(expected, missing);
        }

        [Fact]
        public void ProjectFilesPlaceholdersAndExamples_AreNotFileNames()
        {
            IReadOnlyList<DocFile> docs =
            [
                new DocFile("docs/rules.md", "`PerformanceTester.Cli.csproj`, `<Topic>Tests.cs`, no `Api.cs`, and `XTests.cs` next to `X.cs`."),
            ];
            IReadOnlyList<string> sourceFiles = [];

            var missing = DocReferences.FindMissing(docs, sourceFiles);
            Assert.Empty(missing);
        }
    }
}
