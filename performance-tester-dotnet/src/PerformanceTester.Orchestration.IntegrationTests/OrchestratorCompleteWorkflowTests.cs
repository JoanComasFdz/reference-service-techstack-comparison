using JoanComasFdz.AssertingThat;
using PerformanceTester.IntegrationTesting.Progress;
using PerformanceTester.Orchestration.IntegrationTests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Orchestration.IntegrationTests;

public sealed class OrchestratorCompleteWorkflowTests(ITestOutputHelper output)
    : IntegrationTest(output)
{
    /// <summary>
    /// Comprehensive integration test that verifies the entire orchestration workflow
    /// from service discovery through all test phases to final report generation.
    /// This test consolidates all happy-path scenarios with phase-by-phase assertions.
    /// </summary>
    [Fact]
    public async Task RunTestAsync_CompleteWorkflow_ShouldExecuteAllPhasesSuccessfully()
    {
        // ====================================================================
        // ARRANGE
        // ====================================================================

        const int testPort = 9990;
        const int eventCount = 500;
        const int warmupEventCount = 50;  // Match default from TestConfigurationBuilder

        // Configure ConfigurableReferenceService to handle full workflow
        // It needs to respond to warmup events AND test events
        System.ConfigurableReferenceService.ConfigurePublication(
            eventCount: eventCount,
            warmupEventCount: warmupEventCount);

        await System.ConfigurableReferenceService.ConnectAndSubscribeAsync(listenPort: testPort);
        await System.WaitForServiceHealthyAsync(port: testPort);

        // Create unique results folder for this test run
        var resultsFolder = $"./test-results-{Guid.NewGuid():N}";

        try
        {
            var config = new TestConfigurationBuilder()
                .WithEventCount(eventCount)
                .WithWarmupEventCount(warmupEventCount)
                .WithApiWorkers(1)
                .WithApiDuration(TimeSpan.FromSeconds(10))  // Match expected range 9-12 seconds
                .WithServicePort(testPort)
                .WithResultsFolder(resultsFolder)
                .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
                .Build();

            // Arrange: Create phase awaiter for deterministic phase tracking
            var progress = new ProgressRecorder<TestRunProgress>();

            // ====================================================================
            // ACT
            // ====================================================================

            var run = System.Orchestration.RunTestAsync(config, progress: progress.Report);
            var report = await Asserting.That(run).Succeeds();

            // ====================================================================
            // ASSERT
            // ====================================================================

            Asserting.That(report)
                .DiscoveredTheService()
                .PublishedAndConsumed(eventCount)
                .ConsumedWhilePublishing()
                .ServedEveryApiRequest()
                .MonitoredEveryResource()
                .DescribesTheSystem()
                .RanForAtLeast(TimeSpan.FromSeconds(10))
                .CompletedAllPhases();

            Asserting.That(progress).ReportedPhasesInOrder(
                (TestPhase.Setup, PhaseEvent.Started),
                (TestPhase.Setup, PhaseEvent.Completed),
                (TestPhase.Warmup, PhaseEvent.Started),
                (TestPhase.Warmup, PhaseEvent.Completed),
                (TestPhase.EventTest, PhaseEvent.Started),
                (TestPhase.EventTest, PhaseEvent.Completed),
                (TestPhase.ApiTest, PhaseEvent.Started),
                (TestPhase.ApiTest, PhaseEvent.Completed),
                (TestPhase.Teardown, PhaseEvent.Started),
                (TestPhase.Teardown, PhaseEvent.Completed),
                (TestPhase.Reporting, PhaseEvent.Started),
                (TestPhase.Reporting, PhaseEvent.Completed));

            var results = new ResultsFolder(resultsFolder);
            Asserting.That(results).HoldsEveryReportFile();

            Output.WriteLine($"Publish: {report.Results.Phase1Publish.ThroughputEventsPerSec:F2} events/sec, " +
                            $"consume: {report.Results.Phase2Consume.ThroughputEventsPerSec:F2} events/sec, " +
                            $"API: {report.Results.Phase3Api.ThroughputCallsPerSec:F2} req/sec");
            Output.WriteLine($"Total runtime {report.TotalRuntimeSeconds:F2}s");

            // ====================================================================
            // CLEANUP
            // ====================================================================

            // Remove test results folder
            Directory.Delete(resultsFolder, recursive: true);
        }
        finally
        {
            await System.ConfigurableReferenceService.DisconnectAsync();

            // CRITICAL: Purge ConfigurableReferenceService queue to prevent stale events
            // from affecting subsequent tests. Events published to the shared exchange
            // are routed to ALL bound queues, including this one if it exists.
            await System.RabbitMQ.PurgeQueueAsync(ConfigurableReferenceService.DefaultInputQueueName);
        }
    }
}
