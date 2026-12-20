using JoanComasFdz.AssertingThat;
using PerformanceTester.IntegrationTesting.Progress;
using PerformanceTester.Orchestration.IntegrationTests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Orchestration.IntegrationTests;

/// <summary>
/// Integration tests for process death scenarios.
/// Tests the orchestrator's behavior when the service under test terminates unexpectedly
/// during different phases of the test workflow.
/// </summary>
/// <remarks>
/// These tests must run sequentially because they share the integration test database and the measured test process.
/// The [Collection] attribute ensures xUnit runs them one at a time.
/// </remarks>
[Collection("ProcessDeathTests")]
public sealed class OrchestratorProcessDeathTests(ITestOutputHelper output)
    : IntegrationTest(output)
{
    /// <summary>
    /// Test 2.2: Verifies that when the service dies during event publishing/consumption,
    /// the orchestrator times out with partial progress information.
    /// </summary>
    /// <remarks>
    /// The fake reference service dies after processing 50 events
    /// out of 500 expected, simulating a process crash mid-test.
    /// </remarks>
    [Fact]
    public async Task RunTestAsync_WhenServiceDiesDuringEventPublishing_ShouldTimeoutWithProgress()
    {
        // Arrange
        var testPort = System.ReferenceService.Port;
        const int eventCount = 200;          // Reduced from 500 to make test faster
        const int warmupEventCount = 10;
        const int terminateAfterEvents = 30; // Terminate after 30 input events

        System.ReferenceService.DiesAfterEvents(terminateAfterEvents);
        System.ReferenceService.TakesToAnswer(TimeSpan.FromMilliseconds(100)); // Slow down publishing

        await System.ReferenceService.IsRunningAsync();

        var config = new TestConfigurationBuilder()
            .WithServicePort(testPort)
            .WithWarmupEventCount(warmupEventCount)
            .WithEventCount(eventCount)
            .WithInactivityTimeout(TimeSpan.FromSeconds(5))  // Short timeout to detect service death
            .WithApiDuration(TimeSpan.FromSeconds(5))        // Won't reach this phase
            .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
            .Build();

        try
        {
            // Act & Assert: Should return failure during event consumption with partial progress
            var run = System.Orchestration.RunTestAsync(config);

            var failure = await Asserting.That(run).FailsIn(TestPhase.EventTest);

            // Verify failure message shows partial progress (some events out of 200)
            // The service terminates after processing ~30 input events, which interrupts
            // the output publishing before all 200 events are published
            // Progress format is typically "X/Y" where Y is the expected count
            Asserting.That(failure).MentionsAnyOf("/200", "of 200");

            Output.WriteLine($"Test passed: Failure with message: {failure.Message}");
        }
        finally
        {
            // Cleanup - service may already be disconnected due to simulated death
            try
            {
                await System.ReferenceService.DiesAsync();
            }
            catch (Exception ex)
            {
                Output.WriteLine($"Disconnect warning (expected if service died): {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Test 2.3: Verifies that when the service dies during the warmup phase,
    /// the test aborts with warmup progress information.
    /// </summary>
    /// <remarks>
    /// The fake reference service dies after processing 20 events
    /// during a 50-event warmup phase.
    /// </remarks>
    [Fact]
    public async Task RunTestAsync_WhenServiceDiesDuringWarmup_ShouldAbort()
    {
        // Arrange
        var testPort = System.ReferenceService.Port;
        const int eventCount = 100;
        const int warmupEventCount = 50;
        const int terminateAfterEvents = 20;  // Dies during warmup (before 50 warmup events complete)

        System.ReferenceService.DiesAfterEvents(terminateAfterEvents);

        await System.ReferenceService.IsRunningAsync();

        var config = new TestConfigurationBuilder()
            .WithServicePort(testPort)
            .WithWarmupEventCount(warmupEventCount)
            .WithWarmupInactivityTimeout(TimeSpan.FromSeconds(5))  // Short timeout to detect service death
            .WithEventCount(eventCount)
            .WithInactivityTimeout(TimeSpan.FromSeconds(10))
            .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
            .Build();

        try
        {
            // Act & Assert: Should return failure during warmup phase
            var run = System.Orchestration.RunTestAsync(config);

            var failure = await Asserting.That(run).FailsIn(TestPhase.Warmup);

            // Verify failure message shows warmup progress (partial progress out of 50 warmup events)
            Asserting.That(failure).MentionsAnyOf("/50", "of 50");

            Output.WriteLine($"Test passed: Failure during warmup with message: {failure.Message}");
        }
        finally
        {
            // Cleanup - service may already be disconnected due to simulated death
            try
            {
                await System.ReferenceService.DiesAsync();
            }
            catch (Exception ex)
            {
                Output.WriteLine($"Disconnect warning (expected if service died): {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Test 2.4: Verifies that when the service dies during the API load test phase,
    /// the API test aborts due to consecutive failures.
    /// </summary>
    /// <remarks>
    /// This test configures the service to complete event publishing successfully,
    /// then uses progress recorder to deterministically wait for the API phase to start
    /// before simulating service death by disconnecting the HTTP listener.
    /// </remarks>
    [Fact]
    public async Task RunTestAsync_WhenServiceDiesDuringApiPhase_ShouldAbortApiTest()
    {
        // Arrange
        var testPort = System.ReferenceService.Port;
        const int eventCount = 10;
        const int warmupEventCount = 10;

        // NOTE: Do NOT configure intermittent failures here!
        // The service should work normally until we disconnect it during API phase.

        await System.ReferenceService.IsRunningAsync();

        var config = new TestConfigurationBuilder()
            .WithServicePort(testPort)
            .WithWarmupEventCount(warmupEventCount)
            .WithEventCount(eventCount)
            .WithApiDuration(TimeSpan.FromSeconds(10))
            .WithMaxConsecutiveApiFailures(3)  // Abort after 3 consecutive failures
            .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
            .Build();

        // Create phase awaiter for deterministic phase detection
        var progress = new ProgressRecorder<TestRunProgress>();

        try
        {
            // Start the test with progress reporting
            var testTask = Task.Run(async () =>
            {
                return await System.Orchestration.RunTestAsync(config, progress: progress.Report);
            });

            // Wait until k6 has made some successful requests, so there are successes before the errors
            Output.WriteLine("Waiting for the API test to make requests...");
            await progress.WaitUntilAsync(TestRunProgressQueries.HasCountedApiRequests, TimeSpan.FromSeconds(30));
            Output.WriteLine("API requests counted - now simulating service death");

            // Simulate service death by disconnecting (HTTP listener stops)
            Output.WriteLine("Simulating service death by disconnecting...");
            await System.ReferenceService.DiesAsync();

            // Wait for test to complete (should abort due to HTTP failures)
            var report = await Asserting.That(testTask).Succeeds();

            // Assert: API test should have been aborted due to consecutive failures
            // Should have SOME successes before death, and errors after
            Asserting.That(report)
                .ApiLoadTestWasAborted("consecutive failures")
                .RecordedApiSuccesses()
                .RecordedApiErrors();

            Output.WriteLine($"API test aborted. Success count: {report.Results.Phase3Api.SuccessCount}, " +
                            $"Error count: {report.Results.Phase3Api.ErrorCount}");
            Output.WriteLine($"Abort reason: {report.Results.Phase3Api.AbortReason}");
        }
        finally
        {
            try
            {
                await System.ReferenceService.DiesAsync();
            }
            catch (Exception ex)
            {
                Output.WriteLine($"Disconnect warning (expected if already disconnected): {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Test 2.5: Verifies that when the service dies mid-test, the test handles
    /// it gracefully without crashing, timing out with progress information.
    /// </summary>
    /// <remarks>
    /// This test is similar to Test 2.2 but focuses on verifying graceful handling:
    /// - No unhandled exceptions
    /// - Proper timeout with progress
    /// - Test framework doesn't crash
    /// </remarks>
    [Fact]
    public async Task RunTestAsync_WhenServiceDies_ProcessMetricsShouldStopGracefully()
    {
        // Arrange
        var testPort = System.ReferenceService.Port;
        const int eventCount = 200;
        const int warmupEventCount = 10;
        const int terminateAfterEvents = 30;  // Service dies mid-test (after 30 input events)

        System.ReferenceService.DiesAfterEvents(terminateAfterEvents);
        System.ReferenceService.TakesToAnswer(TimeSpan.FromMilliseconds(100)); // Slow down publishing

        await System.ReferenceService.IsRunningAsync();

        var config = new TestConfigurationBuilder()
            .WithServicePort(testPort)
            .WithWarmupEventCount(warmupEventCount)
            .WithEventCount(eventCount)
            .WithInactivityTimeout(TimeSpan.FromSeconds(5))  // Short timeout to detect service death
            .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
            .Build();

        try
        {
            // Act: Test should return failure gracefully (not crash) when service dies
            var run = System.Orchestration.RunTestAsync(config);

            // Assert: The test framework didn't crash - we got a proper failure result
            // This verifies graceful handling of process death
            var failure = await Asserting.That(run).FailsIn(TestPhase.EventTest);
            // Verify the failure message contains meaningful progress information
            // The message should include how many events were received before timeout
            Asserting.That(failure).Mentions("timeout");

            Output.WriteLine($"Test passed: Graceful failure with message: {failure.Message}");
            Output.WriteLine("Process metrics collection stopped gracefully (no crash occurred)");
        }
        finally
        {
            // Cleanup - service may already be disconnected due to simulated death
            try
            {
                await System.ReferenceService.DiesAsync();
            }
            catch (Exception ex)
            {
                Output.WriteLine($"Disconnect warning (expected if service died): {ex.Message}");
            }
        }
    }
}
