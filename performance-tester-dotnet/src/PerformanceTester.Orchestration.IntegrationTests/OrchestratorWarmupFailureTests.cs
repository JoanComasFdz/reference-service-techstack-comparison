using JoanComasFdz.AssertingThat;
using PerformanceTester.Orchestration.IntegrationTests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Orchestration.IntegrationTests;

/// <summary>
/// Integration tests for warmup phase failure scenarios.
/// Tests validate that the orchestrator properly handles various warmup failure modes:
/// - Consumer timeout (no warmup events received)
/// - Partial warmup completion (warmup succeeds, test phase times out)
/// - API failures during warmup (non-fatal, should continue)
/// - Database clear failures during warmup (fatal, should abort)
/// </summary>
/// <remarks>
/// These tests must run sequentially because they share ConfigurableReferenceService resources.
/// The [Collection] attribute ensures xUnit runs them one at a time.
/// Port range: 9960-9969
/// </remarks>
[Collection("WarmupFailureTests")]
public sealed class OrchestratorWarmupFailureTests(ITestOutputHelper output)
    : IntegrationTest(output)
{
    /// <summary>
    /// Test 1.2: Verifies that warmup consumer timeout aborts the entire test with a clear error message.
    /// Service ACKs incoming events but never publishes warmup response events.
    /// </summary>
    [Fact]
    public async Task RunTestAsync_WhenWarmupConsumerTimesOut_ShouldAbortWithClearMessage()
    {
        // Arrange
        const int testPort = 9960;

        // Configure service to NOT publish any response events (complete silence)
        System.ConfigurableReferenceService.ConfigureNoResponse();

        await System.ConfigurableReferenceService.ConnectAndSubscribeAsync(listenPort: testPort);
        await System.WaitForServiceHealthyAsync(port: testPort);

        var config = new TestConfigurationBuilder()
            .WithServicePort(testPort)
            .WithWarmupEventCount(5)
            .WithWarmupInactivityTimeout(TimeSpan.FromSeconds(2))
            .WithEventCount(100)  // Won't reach this
            .WithApiDuration(TimeSpan.FromSeconds(5))  // Won't reach this
            .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
            .Build();

        try
        {
            // Act & Assert
            var run = System.Orchestration.RunTestAsync(config);

            var failure = await Asserting.That(run).FailsIn(TestPhase.Warmup);

            // Should mention warmup or inactivity in the error message
            Asserting.That(failure).MentionsAnyOf("warmup", "inactivity");

            Output.WriteLine($"Test passed. Failure message: {failure.Message}");
        }
        finally
        {
            await System.ConfigurableReferenceService.DisconnectAsync();
            await System.RabbitMQ.PurgeQueueAsync(ConfigurableReferenceService.DefaultInputQueueName);
        }
    }

    /// <summary>
    /// Test 1.3: Verifies that if warmup succeeds but test events never arrive,
    /// the test times out in the test phase (not warmup).
    /// Service publishes warmup events, then stops publishing.
    /// </summary>
    [Fact]
    public async Task RunTestAsync_WhenServiceOnlyPublishesWarmupEvents_ShouldTimeoutOnTestPhase()
    {
        // Arrange
        const int testPort = 9961;
        const int warmupEventCount = 5;
        const int testEventCount = 10;

        // Configure service to ONLY publish warmup events, then stop
        System.ConfigurableReferenceService.ConfigureWarmupOnly(warmupEventCount: warmupEventCount);

        await System.ConfigurableReferenceService.ConnectAndSubscribeAsync(listenPort: testPort);
        await System.WaitForServiceHealthyAsync(port: testPort);

        var config = new TestConfigurationBuilder()
            .WithServicePort(testPort)
            .WithWarmupEventCount(warmupEventCount)
            .WithWarmupInactivityTimeout(TimeSpan.FromSeconds(3))
            .WithEventCount(testEventCount)
            .WithInactivityTimeout(TimeSpan.FromSeconds(2))  // Short timeout for test phase
            .WithApiDuration(TimeSpan.FromSeconds(5))  // Won't reach this
            .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
            .Build();

        try
        {
            // Act & Assert
            var run = System.Orchestration.RunTestAsync(config);

            var failure = await Asserting.That(run).FailsIn(TestPhase.EventTest);

            // Should timeout during TEST phase showing 0 of expected test events received
            // The progress should show "0/10" (test events, not warmup events)
            var noTestEventReceived = $"0/{testEventCount}";
            Asserting.That(failure).Mentions(noTestEventReceived);

            Output.WriteLine($"Test passed. Failure message: {failure.Message}");
        }
        finally
        {
            await System.ConfigurableReferenceService.DisconnectAsync();
            await System.RabbitMQ.PurgeQueueAsync(ConfigurableReferenceService.DefaultInputQueueName);
        }
    }

    /// <summary>
    /// Test 1.4: Verifies that warmup API call failures are logged but don't abort the test.
    /// Per production behavior, warmup API failures are non-fatal.
    /// </summary>
    [Fact]
    public async Task RunTestAsync_WhenWarmupApiCallsFail_ShouldContinueToTestPhase()
    {
        // Arrange
        const int testPort = 9962;
        const int warmupEventCount = 5;
        const int testEventCount = 10;

        // Configure service to respond to events but return 500 for HTTP
        System.ConfigurableReferenceService.ConfigurePublication(
            eventCount: testEventCount,
            warmupEventCount: warmupEventCount);
        System.ConfigurableReferenceService.ConfigureHttpResponse(statusCode: 500);

        await System.ConfigurableReferenceService.ConnectAndSubscribeAsync(listenPort: testPort);
        await System.WaitForServiceHealthyAsync(port: testPort);

        var resultsFolder = $"./test-results-warmup-api-fail-{Guid.NewGuid():N}";

        var config = new TestConfigurationBuilder()
            .WithServicePort(testPort)
            .WithWarmupEventCount(warmupEventCount)
            .WithWarmupApiCallCount(10)  // 10 warmup API calls, all will fail
            .WithEventCount(testEventCount)
            .WithApiDuration(TimeSpan.FromSeconds(3))
            .WithMaxConsecutiveApiFailures(5)  // Allow some failures during API phase
            .WithResultsFolder(resultsFolder)
            .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
            .Build();

        try
        {
            // Act - Test should complete successfully because warmup API failures are not fatal
            var run = System.Orchestration.RunTestAsync(config);
            var report = await Asserting.That(run).Succeeds();

            // Assert - Verify test actually ran through all phases
            // and that the API phase recorded the 500 responses as errors
            Asserting.That(report)
                .RanEveryTestPhase()
                .RecordedApiErrors();

            Output.WriteLine($"Test passed. API errors recorded: {report.Results.Phase3Api.ErrorCount}");
            Output.WriteLine($"Phases completed - Publish: {report.Results.Phase1Publish.DurationSeconds:F2}s, " +
                           $"Consume: {report.Results.Phase2Consume.DurationSeconds:F2}s, " +
                           $"API: {report.Results.Phase3Api.DurationSeconds:F2}s");
        }
        finally
        {
            await System.ConfigurableReferenceService.DisconnectAsync();
            await System.RabbitMQ.PurgeQueueAsync(ConfigurableReferenceService.DefaultInputQueueName);

            // Clean up results folder
            if (Directory.Exists(resultsFolder))
            {
                Directory.Delete(resultsFolder, recursive: true);
            }
        }
    }

    /// <summary>
    /// Test 1.5: Verifies that database clear failure during warmup aborts the test.
    /// Uses an invalid/non-existent database name to trigger the failure.
    /// </summary>
    [Fact]
    public async Task RunTestAsync_WhenWarmupDatabaseClearFails_ShouldAbort()
    {
        // Arrange
        const int testPort = 9963;
        const int warmupEventCount = 5;

        // Configure service normally (it won't matter - test will fail during DB setup)
        System.ConfigurableReferenceService.ConfigurePublication(
            eventCount: 10,
            warmupEventCount: warmupEventCount);

        await System.ConfigurableReferenceService.ConnectAndSubscribeAsync(listenPort: testPort);
        await System.WaitForServiceHealthyAsync(port: testPort);

        // Use a non-existent database name to trigger failure during database clear
        var missingDatabase = "nonexistent_database_xyz_" + Guid.NewGuid().ToString("N");
        var config = new TestConfigurationBuilder()
            .WithServicePort(testPort)
            .WithWarmupEventCount(warmupEventCount)
            .WithEventCount(10)
            .WithApiDuration(TimeSpan.FromSeconds(3))
            .WithDatabaseName(missingDatabase)
            .Build();

        try
        {
            // Act & Assert - Should fail during setup phase with database error
            var run = System.Orchestration.RunTestAsync(config);

            var failure = await Asserting.That(run).FailsIn(TestPhase.Setup);

            Asserting.That(failure).MentionsAnyOf("database", "does not exist");

            Output.WriteLine($"Failure message: {failure.Message}");
        }
        finally
        {
            await System.ConfigurableReferenceService.DisconnectAsync();
            await System.RabbitMQ.PurgeQueueAsync(ConfigurableReferenceService.DefaultInputQueueName);
        }
    }
}
