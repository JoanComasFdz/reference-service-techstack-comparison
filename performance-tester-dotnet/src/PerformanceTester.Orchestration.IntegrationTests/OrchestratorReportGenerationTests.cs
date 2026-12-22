using JoanComasFdz.AssertingThat;
using PerformanceTester.Orchestration.IntegrationTests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Orchestration.IntegrationTests;

/// <summary>
/// Tests for report generation functionality of the orchestrator.
/// Verifies that test reports are created correctly with valid content.
/// </summary>
public sealed class OrchestratorReportGenerationTests(ITestOutputHelper output)
    : IntegrationTest(output)
{
    /// <summary>
    /// Test 4.2: Verifies that RunTestAsync creates all expected report files.
    /// Expected files: 1 chart PNG + at least 7 JSON files = at least 8 files total.
    /// </summary>
    [Fact]
    public async Task RunTestAsync_ShouldCreateAllExpectedReportFiles()
    {
        // Arrange
        var testPort = System.ReferenceService.Port;
        const int eventCount = 100;
        const int warmupEventCount = 50;

        await System.ReferenceService.IsRunningAsync();

        // Create unique temporary results folder
        var tempPath = Path.GetTempPath();
        var runId = Guid.NewGuid();
        var resultsFolder = Path.Combine(tempPath, $"test-results-{runId}");

        try
        {
            var config = new TestConfigurationBuilder()
                .WithEventCount(eventCount)
                .WithWarmupEventCount(warmupEventCount)
                .WithApiWorkers(1)
                .WithApiDuration(TimeSpan.FromSeconds(5))
                .WithServicePort(testPort)
                .WithResultsFolder(resultsFolder)
                .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
                .Build();

            // Act
            var run = System.Orchestration.RunTestAsync(config);
            await Asserting.That(run).Succeeds();

            // Assert
            var results = new ResultsFolder(resultsFolder);
            Asserting.That(results).HoldsEveryReportFile();
        }
        finally
        {
            await System.ReferenceService.DiesAsync();

            // Clean up temp folder
            if (Directory.Exists(resultsFolder))
            {
                Directory.Delete(resultsFolder, recursive: true);
                Output.WriteLine($"Cleaned up results folder: {resultsFolder}");
            }
        }
    }

    [Fact]
    public async Task RunTestAsync_WhenTheServiceAnswersWithoutStoring_ShouldRecordThatNothingWasStored()
    {
        System.ReferenceService.AnswersWithoutStoring();
        await System.ReferenceService.IsRunningAsync();
        var tempPath = Path.GetTempPath();
        var runId = Guid.NewGuid();
        var resultsFolder = Path.Combine(tempPath, $"test-results-{runId:N}");
        try
        {
            var config = new TestConfigurationBuilder()
                .WithEventCount(100)
                .WithWarmupEventCount(50)
                .WithApiWorkers(1)
                .WithApiDuration(TimeSpan.FromSeconds(2))
                .WithServicePort(System.ReferenceService.Port)
                .WithResultsFolder(resultsFolder)
                .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
                .Build();

            var run = System.Orchestration.RunTestAsync(config);
            var report = await Asserting.That(run).Succeeds();
            Asserting.That(report).RecordsThatNothingWasStored();
        }
        finally
        {
            await System.ReferenceService.DiesAsync();
            if (Directory.Exists(resultsFolder))
            {
                Directory.Delete(resultsFolder, recursive: true);
            }
        }
    }

    [Fact]
    public async Task RunTestAsync_WhenTheServicePublishesSomeAnswersTwice_ShouldRecordFewerRowsThanEvents()
    {
        // Every 10th answer published twice: 91 events answered make the 100 answers the tester waits for, and the
        // service answers no more. No warmup events, so the count starts at the event test.
        System.ReferenceService.PublishesEveryNthAnswerTwice(10);
        System.ReferenceService.AnswersOnlyTheFirstEvents(91);
        await System.ReferenceService.IsRunningAsync();
        var tempPath = Path.GetTempPath();
        var runId = Guid.NewGuid();
        var resultsFolder = Path.Combine(tempPath, $"test-results-{runId:N}");
        try
        {
            var config = new TestConfigurationBuilder()
                .WithEventCount(100)
                .WithWarmupEventCount(0)
                .WithApiWorkers(1)
                .WithApiDuration(TimeSpan.FromSeconds(2))
                .WithServicePort(System.ReferenceService.Port)
                .WithResultsFolder(resultsFolder)
                .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
                .Build();

            var run = System.Orchestration.RunTestAsync(config);
            var report = await Asserting.That(run).Succeeds();
            Asserting.That(report).RecordsFewerRowsThanEvents(rows: 91);
        }
        finally
        {
            await System.ReferenceService.DiesAsync();
            if (Directory.Exists(resultsFolder))
            {
                Directory.Delete(resultsFolder, recursive: true);
            }
        }
    }

    /// <summary>
    /// Test 4.3: Verifies that RunTestAsync throws a clear error when results folder is invalid.
    /// Invalid paths (non-existent readonly paths) should result in IOException,
    /// UnauthorizedAccessException, or DirectoryNotFoundException.
    /// </summary>
    [Fact]
    public async Task RunTestAsync_WhenResultsFolderInvalid_ShouldThrowClearError()
    {
        // Arrange
        var testPort = System.ReferenceService.Port;
        const int eventCount = 100;
        const int warmupEventCount = 50;

        await System.ReferenceService.IsRunningAsync();

        // A directory can never be created underneath a regular file, regardless of OS or
        // privileges (an absolute "/nonexistent/..." path is happily created when running as root).
        var blockingFile = Path.GetTempFileName();

        try
        {
            var invalidResultsFolder = Path.Combine(blockingFile, "results");

            var config = new TestConfigurationBuilder()
                .WithEventCount(eventCount)
                .WithWarmupEventCount(warmupEventCount)
                .WithApiWorkers(1)
                .WithApiDuration(TimeSpan.FromSeconds(5))
                .WithServicePort(testPort)
                .WithResultsFolder(invalidResultsFolder)
                .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
                .Build();

            // Act & Assert
            var run = System.Orchestration.RunTestAsync(config);
            var failure = await Asserting.That(run).Fails();
            Asserting.That(failure).MentionsAnyOf("access", "path", "directory", "file", "denied");

            Output.WriteLine($"Got expected failure: {failure.Phase} - {failure.Message}");
        }
        finally
        {
            File.Delete(blockingFile);
            await System.ReferenceService.DiesAsync();
        }
    }

    /// <summary>
    /// Test 4.4: Verifies that RunTestAsync creates results folder if it doesn't exist.
    /// This includes nested directory structures.
    /// </summary>
    [Fact]
    public async Task RunTestAsync_WhenResultsFolderNotExists_ShouldCreateIt()
    {
        // Arrange
        var testPort = System.ReferenceService.Port;
        const int eventCount = 100;
        const int warmupEventCount = 50;

        await System.ReferenceService.IsRunningAsync();

        // Create path with nested non-existent directories
        var tempPath = Path.GetTempPath();
        var nestedId = Guid.NewGuid();
        var runId = Guid.NewGuid();
        var nestedResultsFolder = Path.Combine(tempPath, $"nested-{nestedId}", "deep", $"test-results-{runId}");

        // Get the root of the nested path for cleanup
        var nestedFolderName = nestedResultsFolder.Split(Path.DirectorySeparatorChar)
            .SkipWhile(p => !p.StartsWith("nested-"))
            .First();
        var rootNestedFolder = Path.Combine(tempPath, nestedFolderName);

        try
        {
            // Verify folder does NOT exist before test
            var results = new ResultsFolder(nestedResultsFolder);
            Asserting.That(results).DoesNotExist();

            var config = new TestConfigurationBuilder()
                .WithEventCount(eventCount)
                .WithWarmupEventCount(warmupEventCount)
                .WithApiWorkers(1)
                .WithApiDuration(TimeSpan.FromSeconds(5))
                .WithServicePort(testPort)
                .WithResultsFolder(nestedResultsFolder)
                .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
                .Build();

            // Act
            var run = System.Orchestration.RunTestAsync(config);
            await Asserting.That(run).Succeeds();

            // Assert - folder IS created after test, with the report files in it
            Asserting.That(results).HoldsReportFiles();
        }
        finally
        {
            await System.ReferenceService.DiesAsync();

            // Clean up nested directories - delete from root
            if (Directory.Exists(rootNestedFolder))
            {
                Directory.Delete(rootNestedFolder, recursive: true);
                Output.WriteLine($"Cleaned up nested folder: {rootNestedFolder}");
            }
        }
    }

    /// <summary>
    /// Test 4.5: Verifies that all generated JSON report files contain valid JSON.
    /// Each .json file should be parseable by JsonDocument.Parse() without exceptions.
    /// </summary>
    [Fact]
    public async Task RunTestAsync_GeneratedReports_ShouldBeValidJson()
    {
        // Arrange
        var testPort = System.ReferenceService.Port;
        const int eventCount = 100;
        const int warmupEventCount = 50;

        await System.ReferenceService.IsRunningAsync();

        // Create unique temporary results folder
        var tempPath = Path.GetTempPath();
        var runId = Guid.NewGuid();
        var resultsFolder = Path.Combine(tempPath, $"test-results-{runId}");

        try
        {
            var config = new TestConfigurationBuilder()
                .WithEventCount(eventCount)
                .WithWarmupEventCount(warmupEventCount)
                .WithApiWorkers(1)
                .WithApiDuration(TimeSpan.FromSeconds(5))
                .WithServicePort(testPort)
                .WithResultsFolder(resultsFolder)
                .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
                .Build();

            // Act
            var run = System.Orchestration.RunTestAsync(config);
            await Asserting.That(run).Succeeds();

            // Assert
            var results = new ResultsFolder(resultsFolder);
            await Asserting.That(results).HoldsOnlyValidJson();
        }
        finally
        {
            await System.ReferenceService.DiesAsync();

            // Clean up temp folder
            if (Directory.Exists(resultsFolder))
            {
                Directory.Delete(resultsFolder, recursive: true);
                Output.WriteLine($"Cleaned up results folder: {resultsFolder}");
            }
        }
    }
}
