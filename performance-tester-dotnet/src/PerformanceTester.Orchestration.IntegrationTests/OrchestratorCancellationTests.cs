using JoanComasFdz.AssertingThat;
using PerformanceTester.Orchestration.IntegrationTests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Orchestration.IntegrationTests;

public sealed class OrchestratorCancellationTests(ITestOutputHelper output)
    : IntegrationTest(output)
{
    [Fact]
    public async Task RunTestAsync_WhenCancelledDuringEventPhase_ShouldStopGracefully()
    {
        // Arrange
        var testPort = System.ReferenceService.Port;
        const int warmupEventCount = 10;  // Small warmup to quickly get to event phase

        await System.ReferenceService.IsRunningAsync();

        var config = new TestConfigurationBuilder()
            .WithEventCount(10000)                       // Large count to ensure we're in event phase
            .WithWarmupEventCount(warmupEventCount)
            .WithApiDuration(TimeSpan.FromSeconds(1))    // Short (won't reach this phase)
            .WithServicePort(testPort)
            .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
            .Build();

        using var cts = new CancellationTokenSource();
        cts.CancelAfter(TimeSpan.FromSeconds(2)); // Cancel while processing events

        try
        {
            // Act & Assert
            // When cancelled during event phase, the orchestrator should stop gracefully.
            // The exact exception type depends on which component detects cancellation first:
            // - Publisher: OperationCanceledException (from ThrowIfCancellationRequested)
            // - Consumer: TaskCanceledException (from TrySetCanceled)
            var run = System.Orchestration.RunTestAsync(config, cancellationToken: cts.Token);
            await Asserting.That(run).IsCancelled();
        }
        finally
        {
            await System.ReferenceService.DiesAsync();
        }
    }

    [Fact]
    public async Task RunTestAsync_WhenCancelledDuringApiPhase_ShouldStopGracefully()
    {
        // Arrange
        var testPort = System.ReferenceService.Port;

        await System.ReferenceService.IsRunningAsync();

        var config = new TestConfigurationBuilder()
            .WithEventCount(1)                           // Minimal events to quickly reach API phase
            .WithApiDuration(TimeSpan.FromMinutes(1))    // Long duration to ensure we're in API phase
            .WithServicePort(testPort)
            .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
            .Build();

        using var cts = new CancellationTokenSource();
        cts.CancelAfter(TimeSpan.FromSeconds(5)); // Cancel while in API load test phase

        try
        {
            // Act & Assert
            // When cancelled during API phase, the orchestrator should stop gracefully.
            var run = System.Orchestration.RunTestAsync(config, cancellationToken: cts.Token);
            await Asserting.That(run).IsCancelled();
        }
        finally
        {
            await System.ReferenceService.DiesAsync();
        }
    }
}
