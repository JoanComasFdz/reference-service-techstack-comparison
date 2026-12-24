namespace PerformanceTester.Architecture.Tests;

public sealed class TestFoldersTests
{
    [Fact]
    public void EveryTestOfAType_SitsInTheFolderThatMirrorsIt()
    {
        var files = SourceFiles.ListUnderSrc();

        var misplaced = TestFolders.FindMisplaced(files);
        var listed = string.Join(Environment.NewLine, misplaced);
        Assert.True(
            misplaced.Count == 0,
            $"Move each test to the folder that mirrors its type's folder (architecture.md, Files and folders):{Environment.NewLine}{listed}");
    }

    public sealed class FindMisplaced
    {
        [Fact]
        public void ATestInTheMirroredFolder_IsInPlace()
        {
            IReadOnlyList<string> files =
            [
                "PerformanceTester.Reporting/Files/ReportFiles.cs",
                "PerformanceTester.Reporting.Tests/Files/ReportFilesTests.cs",
            ];

            var misplaced = TestFolders.FindMisplaced(files);
            Assert.Empty(misplaced);
        }

        [Fact]
        public void ATestLeftBehindWhenItsTypeMoved_IsMisplaced()
        {
            IReadOnlyList<string> files =
            [
                "PerformanceTester.Reporting/Files/Iso8601DateTimeConverter.cs",
                "PerformanceTester.Reporting.IntegrationTests/Shared/Utilities/Iso8601DateTimeConverterTests.cs",
            ];
            IReadOnlyList<string> expected = [files[1]];

            var misplaced = TestFolders.FindMisplaced(files);
            Assert.Equal(expected, misplaced);
        }

        [Fact]
        public void ATestAtTheRootOfATypeInAFolder_IsMisplaced()
        {
            IReadOnlyList<string> files =
            [
                "PerformanceTester.Reporting/Commands/CommandRunner.cs",
                "PerformanceTester.Reporting.IntegrationTests/CommandRunnerTests.cs",
            ];
            IReadOnlyList<string> expected = [files[1]];

            var misplaced = TestFolders.FindMisplaced(files);
            Assert.Equal(expected, misplaced);
        }

        [Fact]
        public void ATestOfATypeAtTheRoot_IsInPlaceAtTheRoot()
        {
            IReadOnlyList<string> files =
            [
                "PerformanceTester.Orchestration/Orchestrator.cs",
                "PerformanceTester.Orchestration.Tests/OrchestratorTests.cs",
            ];

            var misplaced = TestFolders.FindMisplaced(files);
            Assert.Empty(misplaced);
        }

        [Fact]
        public void AScenarioTestNamedAfterNoType_IsLeftAlone()
        {
            IReadOnlyList<string> files =
            [
                "PerformanceTester.Orchestration/Orchestrator.cs",
                "PerformanceTester.Orchestration.IntegrationTests/OrchestratorApiAbortTests.cs",
            ];

            var misplaced = TestFolders.FindMisplaced(files);
            Assert.Empty(misplaced);
        }

        [Fact]
        public void ATypeOfAnotherProjectWithTheSameName_IsNotCompared()
        {
            IReadOnlyList<string> files =
            [
                "PerformanceTester.SystemMonitoring/Reading/ProcMeminfo.cs",
                "PerformanceTester.Reporting/Linux/ProcMeminfo.cs",
                "PerformanceTester.SystemMonitoring.Tests/Reading/ProcMeminfoTests.cs",
            ];

            var misplaced = TestFolders.FindMisplaced(files);
            Assert.Empty(misplaced);
        }
    }
}
