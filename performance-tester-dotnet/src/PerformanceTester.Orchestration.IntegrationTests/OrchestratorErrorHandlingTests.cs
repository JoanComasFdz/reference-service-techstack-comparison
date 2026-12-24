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
        var testPort = System.ReferenceService.Port;
        await System.ReferenceService.IsRunningAsync();
        var config = new TestConfigurationBuilder()
            .WithEventCount(10)
            .WithServicePort(testPort)
            .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
            .Build();
        using var orchestration = System.BuildOrchestrationWithUnreachableRabbitMq();

        try
        {
            // Act
            var run = orchestration.RunTestAsync(config);

            // Assert: the event consumer connects in Setup, after the service was found; the broker's absence is its failure.
            var failure = await Asserting.That(run).FailsIn(TestPhase.Setup);
            Asserting.That(failure).StartsWith("RabbitMQ can't be reached");
        }
        finally
        {
            await System.ReferenceService.DiesAsync();
        }
    }

    [Fact]
    public async Task RunTestAsync_WhenTheOrchestratorAlreadyRan_ShouldRunAgain()
    {
        // Arrange: a first run that ends in Setup, after Teardown disconnected what it connected.
        var testPort = System.ReferenceService.Port;
        await System.ReferenceService.IsRunningAsync();
        var config = new TestConfigurationBuilder()
            .WithEventCount(10)
            .WithServicePort(testPort)
            .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
            .Build();
        using var orchestration = System.BuildOrchestrationWithUnreachableRabbitMq();

        try
        {
            var first = orchestration.RunTestAsync(config);
            await Asserting.That(first).FailsIn(TestPhase.Setup);

            // Act
            var second = orchestration.RunTestAsync(config);

            // Assert: the second run runs its phases again, and fails in Setup for the same reason.
            var failure = await Asserting.That(second).FailsIn(TestPhase.Setup);
            Asserting.That(failure).StartsWith("RabbitMQ can't be reached");
        }
        finally
        {
            await System.ReferenceService.DiesAsync();
        }
    }

    [Fact]
    public async Task RunTestAsync_WhenServiceNotRunning_ShouldFailGracefully()
    {
        // Arrange: nothing listens on the reference service's port, so service discovery finds no process there.
        System.ReferenceService.IsNotRunning();
        var config = new TestConfigurationBuilder()
            .WithEventCount(10)
            .WithServicePort(System.ReferenceService.Port)
            .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
            .Build();

        // Act
        var run = System.Orchestration.RunTestAsync(config);

        // Assert
        var failure = await Asserting.That(run).FailsIn(TestPhase.Setup);
        Asserting.That(failure)
            .Mentions("No service found")
            .Mentions($"port {config.ServicePort}");
    }

    [Fact]
    public async Task RunTestAsync_WhenConsumerTimeout_ShouldIncludeReceivedCount()
    {
        // Arrange: the service answers the warmup event and the first test event, then stops answering,
        // so the event test gets 1 of its 2 answers and hits the inactivity timeout.
        var config = new TestConfigurationBuilder()
            .WithWarmupEventCount(1)
            .WithWarmupApiCallCount(3)
            .WithWarmupInactivityTimeout(TimeSpan.FromSeconds(2))
            .WithEventCount(2)
            .WithInactivityTimeout(TimeSpan.FromSeconds(2))
            .WithServicePort(System.ReferenceService.Port)
            .WithDatabaseName(OrchestrationSystem.IntegrationTestDatabaseName)
            .Build();
        System.ReferenceService.AnswersOnlyTheFirstEvents(config.WarmupEventCount.Value + 1);
        await System.ReferenceService.IsRunningAsync();

        // Act
        var run = System.Orchestration.RunTestAsync(config);

        // Assert
        var failure = await Asserting.That(run).FailsIn(TestPhase.EventTest);
        Asserting.That(failure)
            .Mentions("Inactivity timeout")
            .Mentions("1/2");
    }
}
