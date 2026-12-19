using JoanComasFdz.AssertingThat;
using PerformanceTester.IntegrationTesting.Progress;
using PerformanceTester.Orchestration.IntegrationTests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Orchestration.IntegrationTests;

/// <summary>
/// Integration tests for API load test abort functionality.
/// Tests the abort behavior when consecutive API failures exceed threshold.
/// </summary>
/// <remarks>
/// These tests must run sequentially because they share ConfigurableReferenceService resources.
/// The [Collection] attribute ensures xUnit runs them one at a time.
/// </remarks>
[Collection("ApiAbortTests")]
public sealed class OrchestratorApiAbortTests(ITestOutputHelper output)
    : IntegrationTest(output)
{
    /// <summary>
    /// Verifies that when API server returns errors consistently, the load test aborts
    /// and reports the abort reason in the test report.
    /// </summary>
    [Fact]
    public async Task RunTestAsync_WhenApiServerReturnsErrors_ShouldAbortAndReportReason()
    {
        // Arrange
        System.ConfigurableReferenceService.ConfigureHttpResponse(statusCode: 500);
        System.ConfigurableReferenceService.ConfigurePublication(
            eventCount: 1,
            warmupEventCount: 1);

        var config = new TestConfigurationBuilder()
            .WithEventCount(1)
            .WithWarmupEventCount(1)
            .WithWarmupApiCallCount(3)
            .WithApiDuration(TimeSpan.FromSeconds(10))
            .WithMaxConsecutiveApiFailures(3)
            .WithServicePort(9991)
            .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
            .Build();

        try
        {
            await System.ConfigurableReferenceService.ConnectAndSubscribeAsync(listenPort: config.ServicePort.Value);
            await System.WaitForServiceHealthyAsync(port: config.ServicePort.Value, timeout: TimeSpan.FromSeconds(10));

            // Act
            var progress = new ProgressRecorder<TestRunProgress>();
            var result = await System.Orchestration.RunTestAsync(config, progress: progress.Report);
            Assert.True(result.IsSuccess, $"Expected success but got failure: {(result.IsFailure ? result.FailureError.Message : "")}");
            var report = result.SuccessValue;

            // Assert
            await Asserting.That(report).ApiLoadTestWasAborted("consecutive failures");

            Assert.True(report.Results.Phase3Api.ErrorCount > 0,
                "Should have recorded errors");

            // Verify API phase was reported as failed (not completed)
            Asserting.That(progress).ReportedPhaseFailed(TestPhase.ApiTest);

            Output.WriteLine($"API test aborted as expected after {report.Results.Phase3Api.DurationSeconds:F2}s");
            Output.WriteLine($"Abort reason: {report.Results.Phase3Api.AbortReason}");
        }
        finally
        {
            await System.ConfigurableReferenceService.DisconnectAsync();
            await System.RabbitMQ.PurgeQueueAsync(ConfigurableReferenceService.DefaultInputQueueName);
        }
    }

    /// <summary>
    /// Verifies that when MaxConsecutiveApiFailures is set to 0 (disabled),
    /// the API load test runs for the full configured duration regardless of failures.
    /// </summary>
    [Fact]
    public async Task RunTestAsync_WhenAbortDisabled_ShouldCompleteFullDuration()
    {
        // Arrange
        System.ConfigurableReferenceService.ConfigureHttpResponse(statusCode: 500);
        System.ConfigurableReferenceService.ConfigurePublication(
            eventCount: 1,
            warmupEventCount: 1);

        var apiDuration = TimeSpan.FromSeconds(5);
        var config = new TestConfigurationBuilder()
            .WithEventCount(1)
            .WithWarmupEventCount(1)
            .WithWarmupApiCallCount(3)
            .WithApiDuration(apiDuration)
            .WithMaxConsecutiveApiFailures(0) // Disabled
            .WithServicePort(9992)
            .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
            .Build();

        try
        {
            await System.ConfigurableReferenceService.ConnectAndSubscribeAsync(listenPort: config.ServicePort.Value);
            await System.WaitForServiceHealthyAsync(port: config.ServicePort.Value, timeout: TimeSpan.FromSeconds(10));

            // Act
            var progress = new ProgressRecorder<TestRunProgress>();
            var result = await System.Orchestration.RunTestAsync(config, progress: progress.Report);
            Assert.True(result.IsSuccess, $"Expected success but got failure: {(result.IsFailure ? result.FailureError.Message : "")}");
            var report = result.SuccessValue;

            // Assert
            await Asserting.That(report).ApiLoadTestCompletedWithoutAbort();

            // Verify API phase completed successfully (not failed/aborted)
            Asserting.That(progress).ReportedPhasesInOrder(
                (TestPhase.ApiTest, PhaseEvent.Started),
                (TestPhase.ApiTest, PhaseEvent.Completed));

            Output.WriteLine($"API test completed full duration: {report.Results.Phase3Api.DurationSeconds:F2}s");
            Output.WriteLine($"Errors recorded: {report.Results.Phase3Api.ErrorCount}");
        }
        finally
        {
            await System.ConfigurableReferenceService.DisconnectAsync();
            await System.RabbitMQ.PurgeQueueAsync(ConfigurableReferenceService.DefaultInputQueueName);
        }
    }

    /// <summary>
    /// Verifies that with a higher abort threshold, intermittent failures
    /// (non-consecutive) don't trigger an abort.
    /// </summary>
    [Fact]
    public async Task RunTestAsync_WithHigherAbortThreshold_ShouldTolerateIntermittentFailures()
    {
        // Arrange
        System.ConfigurableReferenceService.ConfigureIntermittentFailures(failEveryNthRequest: 3);
        System.ConfigurableReferenceService.ConfigurePublication(
            eventCount: 1,
            warmupEventCount: 1);

        var apiDuration = TimeSpan.FromSeconds(10);
        var config = new TestConfigurationBuilder()
            .WithEventCount(1)
            .WithWarmupEventCount(1)
            .WithWarmupApiCallCount(3)
            .WithApiDuration(apiDuration)
            .WithMaxConsecutiveApiFailures(10) // High tolerance
            .WithServicePort(9993)
            .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
            .Build();

        try
        {
            await System.RabbitMQ.PurgeQueueAsync(ConfigurableReferenceService.DefaultInputQueueName);
            await System.ConfigurableReferenceService.ConnectAndSubscribeAsync(listenPort: config.ServicePort.Value);
            await System.WaitForServiceHealthyAsync(port: config.ServicePort.Value, timeout: TimeSpan.FromSeconds(10));

            // Act
            var result = await System.Orchestration.RunTestAsync(config);
            Assert.True(result.IsSuccess, $"Expected success but got failure: {(result.IsFailure ? result.FailureError.Message : "")}");
            var report = result.SuccessValue;

            // Assert
            await Asserting.That(report).ApiLoadTestCompletedWithoutAbort();

            Assert.True(report.Results.Phase3Api.ErrorCount > 0,
                "Should have some errors from intermittent failures");
            Assert.True(report.Results.Phase3Api.SuccessCount > 0,
                "Should have some successes between failures");

            Output.WriteLine($"API test completed without abort despite {report.Results.Phase3Api.ErrorCount} errors");
            Output.WriteLine($"Success count: {report.Results.Phase3Api.SuccessCount}");
        }
        finally
        {
            await System.ConfigurableReferenceService.DisconnectAsync();
            await System.RabbitMQ.PurgeQueueAsync(ConfigurableReferenceService.DefaultInputQueueName);
        }
    }

    /// <summary>
    /// Verifies that after the read API test, the write API test posts events to /instrument-status and is reported
    /// apart from the read test.
    /// </summary>
    [Fact]
    public async Task RunTestAsync_WhenTheServiceStoresEvents_ShouldReportTheWriteApiTestApart()
    {
        // Arrange
        System.ConfigurableReferenceService.ConfigureHttpResponse(statusCode: 200);
        System.ConfigurableReferenceService.ConfigurePublication(
            eventCount: 1,
            warmupEventCount: 1);

        var apiDuration = TimeSpan.FromSeconds(3);
        var config = new TestConfigurationBuilder()
            .WithEventCount(1)
            .WithWarmupEventCount(1)
            .WithWarmupApiCallCount(3)
            .WithApiDuration(apiDuration)
            .WithServicePort(9994)
            .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
            .Build();

        try
        {
            await System.ConfigurableReferenceService.ConnectAndSubscribeAsync(listenPort: config.ServicePort.Value);
            await System.WaitForServiceHealthyAsync(port: config.ServicePort.Value, timeout: TimeSpan.FromSeconds(10));

            // Act
            var progress = new ProgressRecorder<TestRunProgress>();
            var result = await System.Orchestration.RunTestAsync(config, progress: progress.Report);
            Assert.True(result.IsSuccess, $"Expected success but got failure: {(result.IsFailure ? result.FailureError.Message : "")}");
            var report = result.SuccessValue;

            // Assert
            var writeApi = Assert.IsType<Reporting.ApiResults>(report.Results.Phase4WriteApi);
            Assert.True(writeApi.TotalRequests > 0, "Expected the write API test to make requests");
            Assert.Equal(0, writeApi.ErrorCount);
            Assert.False(writeApi.WasAborted);
            Assert.NotEmpty(report.WriteApiThroughputSamples);
            Assert.Equal($"http://localhost:{config.ServicePort.Value}/instrument-status", report.Configuration.WriteApiEndpoint);
            Asserting.That(progress).ReportedPhasesInOrder(
                (TestPhase.ApiTest, PhaseEvent.Completed),
                (TestPhase.WriteApiTest, PhaseEvent.Started),
                (TestPhase.WriteApiTest, PhaseEvent.Completed),
                (TestPhase.Teardown, PhaseEvent.Started));
        }
        finally
        {
            await System.ConfigurableReferenceService.DisconnectAsync();
            await System.RabbitMQ.PurgeQueueAsync(ConfigurableReferenceService.DefaultInputQueueName);
        }
    }
}
