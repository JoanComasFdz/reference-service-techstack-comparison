namespace PerformanceTester.Architecture.Tests;

public sealed class TestFoldersTests
{
    [Fact]
    public void EveryTestOfATypeSitsInTheFolderThatMirrorsIt()
    {
        var files = SourceFiles.UnderSrc();

        var misplaced = TestFolders.Misplaced(files);
        var listed = string.Join(Environment.NewLine, misplaced);
        Assert.True(
            misplaced.Count == 0,
            $"Move each test to the folder that mirrors its type's folder (architecture.md, Files and folders):{Environment.NewLine}{listed}");
    }

    [Fact]
    public void ATestInTheMirroredFolderIsInPlace()
    {
        IReadOnlyList<string> files =
        [
            "PerformanceTester.Reporting/Files/ReportFiles.cs",
            "PerformanceTester.Reporting.Tests/Files/ReportFilesTests.cs",
        ];

        var misplaced = TestFolders.Misplaced(files);
        Assert.Empty(misplaced);
    }

    [Fact]
    public void ATestLeftBehindWhenItsTypeMovedIsMisplaced()
    {
        IReadOnlyList<string> files =
        [
            "PerformanceTester.Reporting/Files/Iso8601DateTimeConverter.cs",
            "PerformanceTester.Reporting.IntegrationTests/Shared/Utilities/Iso8601DateTimeConverterTests.cs",
        ];
        IReadOnlyList<string> expected = [files[1]];

        var misplaced = TestFolders.Misplaced(files);
        Assert.Equal(expected, misplaced);
    }

    [Fact]
    public void ATestAtTheRootOfATypeInAFolderIsMisplaced()
    {
        IReadOnlyList<string> files =
        [
            "PerformanceTester.Reporting/Commands/CommandRunner.cs",
            "PerformanceTester.Reporting.IntegrationTests/CommandRunnerTests.cs",
        ];
        IReadOnlyList<string> expected = [files[1]];

        var misplaced = TestFolders.Misplaced(files);
        Assert.Equal(expected, misplaced);
    }

    [Fact]
    public void ATestOfATypeAtTheRootSitsAtTheRoot()
    {
        IReadOnlyList<string> files =
        [
            "PerformanceTester.Orchestration/Orchestrator.cs",
            "PerformanceTester.Orchestration.Tests/OrchestratorTests.cs",
        ];

        var misplaced = TestFolders.Misplaced(files);
        Assert.Empty(misplaced);
    }

    [Fact]
    public void AScenarioTestNamedAfterNoTypeIsLeftAlone()
    {
        IReadOnlyList<string> files =
        [
            "PerformanceTester.Orchestration/Orchestrator.cs",
            "PerformanceTester.Orchestration.IntegrationTests/OrchestratorApiAbortTests.cs",
        ];

        var misplaced = TestFolders.Misplaced(files);
        Assert.Empty(misplaced);
    }

    [Fact]
    public void ATypeOfAnotherProjectWithTheSameNameIsNotCompared()
    {
        IReadOnlyList<string> files =
        [
            "PerformanceTester.SystemMonitoring/Reading/ProcMeminfo.cs",
            "PerformanceTester.Reporting/Linux/ProcMeminfo.cs",
            "PerformanceTester.SystemMonitoring.Tests/Reading/ProcMeminfoTests.cs",
        ];

        var misplaced = TestFolders.Misplaced(files);
        Assert.Empty(misplaced);
    }
}
