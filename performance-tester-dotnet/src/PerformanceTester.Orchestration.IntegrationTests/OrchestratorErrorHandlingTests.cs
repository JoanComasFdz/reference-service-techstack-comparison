using JoanComasFdz.AssertingThat;
using PerformanceTester.Orchestration.IntegrationTests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace PerformanceTester.Orchestration.IntegrationTests;

public sealed class OrchestratorErrorHandlingTests(ITestOutputHelper output)
    : IntegrationTest(output)
{
    [Fact]
    public async Task RunTestAsync_WhenRabbitMqCantBeReached_ShouldFailInSetup()
    {
        // Arrange: a service that is found, and an orchestrator whose RabbitMQ doesn't listen.
        const int testPort = 9997;
        System.ConfigurableReferenceService.ConfigurePublication(eventCount: 10, warmupEventCount: 5);
        await System.ConfigurableReferenceService.ConnectAndSubscribeAsync(listenPort: testPort);
        await System.WaitForServiceHealthyAsync(port: testPort);
        var config = new TestConfigurationBuilder()
            .WithEventCount(10)
            .WithServicePort(testPort)
            .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
            .Build();
        using var orchestration = System.OrchestrationWithUnreachableRabbitMq();

        try
        {
            // Act
            var run = orchestration.RunTestAsync(config);

            // Assert: the host starts in Setup, after the service was found; the broker's absence is its failure.
            var failure = await Asserting.That(run).FailsIn(TestPhase.Setup);
            Asserting.That(failure).StartsWith("RabbitMQ can't be reached");
        }
        finally
        {
            await System.ConfigurableReferenceService.DisconnectAsync();
            await System.RabbitMQ.PurgeQueueAsync(ConfigurableReferenceService.DefaultInputQueueName);
        }
    }

    [Fact]
    public async Task RunTestAsync_WhenTheOrchestratorAlreadyRan_ShouldThrowWithoutRunningAnyPhase()
    {
        // Arrange: a first run that ends in Setup, after the host started and stopped.
        const int testPort = 9996;
        System.ConfigurableReferenceService.ConfigurePublication(eventCount: 10, warmupEventCount: 5);
        await System.ConfigurableReferenceService.ConnectAndSubscribeAsync(listenPort: testPort);
        await System.WaitForServiceHealthyAsync(port: testPort);
        var config = new TestConfigurationBuilder()
            .WithEventCount(10)
            .WithServicePort(testPort)
            .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
            .Build();
        using var orchestration = System.OrchestrationWithUnreachableRabbitMq();

        try
        {
            var first = orchestration.RunTestAsync(config);
            await Asserting.That(first).FailsIn(TestPhase.Setup);

            // Act & Assert
            await Asserting.That(orchestration).RunsOnlyOnce(config);
        }
        finally
        {
            await System.ConfigurableReferenceService.DisconnectAsync();
            await System.RabbitMQ.PurgeQueueAsync(ConfigurableReferenceService.DefaultInputQueueName);
        }
    }

    [Fact]
    public async Task RunTestAsync_WhenServiceNotRunning_ShouldFailGracefully()
    {
        // Arrange
        // No service started - ConfigurableReferenceService not connected
        // Service discovery will timeout trying to find process on port

        var config = new TestConfigurationBuilder()
            .WithEventCount(10)
            .WithServicePort(9998)  // Use dedicated port that has no listener
            .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
            .Build();

        try
        {
            // Act & Assert
            var run = System.Orchestration.RunTestAsync(config);

            var failure = await Asserting.That(run).FailsIn(TestPhase.Setup);
            var portMention = $"port {config.ServicePort}";
            Asserting.That(failure)
                .Mentions("No service found")
                .Mentions(portMention);
        }
        finally
        {
            // CRITICAL: Purge ConfigurableReferenceService queue to prevent stale events
            // from affecting subsequent tests. Events published to the shared exchange
            // are routed to ALL bound queues, including this one if it exists.
            await System.RabbitMQ.PurgeQueueAsync(ConfigurableReferenceService.DefaultInputQueueName);
        }
    }

    [Fact]
    public async Task RunTestAsync_WhenConsumerTimeout_ShouldIncludeReceivedCount()
    {
        // Arrange
        // Use ConfigurableReferenceService as a minimal test service
        // Timeline:
        //   Warmup phase: Orchestrator publishes 1 events
        //                 ConfigurableReferenceService responds to each immediately (acts like real service)
        //   Test phase:   Orchestrator publishes 2 events, expects 2 back
        //                 ConfigurableReferenceService triggers on event #2 (first after 1 warmup events)
        //                 ConfigurableReferenceService publishes only 1 event → TIMEOUT!
        var config = new TestConfigurationBuilder()
            .WithWarmupEventCount(1)
            .WithWarmupApiCallCount(3)
            .WithWarmupInactivityTimeout(TimeSpan.FromSeconds(2))
            .WithEventCount(2)
            .WithInactivityTimeout(TimeSpan.FromSeconds(2))  // Short timeout to detect missing events
            .WithServicePort(9999)  // Use test port for ConfigurableReferenceService
            .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
            .Build();

        System.ConfigurableReferenceService.ConfigurePublication(
            eventCount: 1,              // Publish only 1 event (orchestrator expects 2)
            warmupEventCount: config.WarmupEventCount.Value);

        try
        {
            // CRITICAL: Purge the queue BEFORE connecting to remove stale events from previous tests
            await System.RabbitMQ.PurgeQueueAsync(ConfigurableReferenceService.DefaultInputQueueName);

            // Make ConfigurableReferenceService discoverable on the test port (recreates its queue)
            await System.ConfigurableReferenceService.ConnectAndSubscribeAsync(listenPort: config.ServicePort.Value);

            // Wait for service to be fully ready (RabbitMQ subscription established)
            // Health check polls /health endpoint until service reports ready status
            await System.WaitForServiceHealthyAsync(port: config.ServicePort.Value, timeout: TimeSpan.FromSeconds(10));

            // Act & Assert: Should return failure with progress info
            var run = System.Orchestration.RunTestAsync(config);

            var failure = await Asserting.That(run).FailsIn(TestPhase.EventTest);
            Asserting.That(failure)
                .Mentions("Inactivity timeout")
                .Mentions("1/2");  // Received 1 out of 2
        }
        finally
        {
            await System.ConfigurableReferenceService.DisconnectAsync();

            // CRITICAL: Purge ConfigurableReferenceService queue to prevent stale events
            // from affecting subsequent tests.
            await System.RabbitMQ.PurgeQueueAsync(ConfigurableReferenceService.DefaultInputQueueName);
        }
    }
}
