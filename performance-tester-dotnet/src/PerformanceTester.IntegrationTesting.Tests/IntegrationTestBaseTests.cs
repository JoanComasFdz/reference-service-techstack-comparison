using JoanComasFdz.AssertingThat;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PerformanceTester.IntegrationTesting.Logging;
using PerformanceTester.IntegrationTesting.Tests.Infrastructure;

namespace PerformanceTester.IntegrationTesting.Tests;

[Collection("RabbitMQ Tests")]
public class IntegrationTestBaseTests(Xunit.Abstractions.ITestOutputHelper output) : ContainerIntegrationTestBase<ContainerSystem>(output)
{
    [Fact]
    public async Task ContainerManager_StartsPostgreSQLContainer_Successfully()
    {
        // Arrange - already done by base class InitializeAsync

        // Act & Assert - a connection opens and answers a query
        await Asserting.That(System.PostgreSQL).AnswersQueries();
    }

    [Fact]
    public async Task ContainerManager_StartsRabbitMQContainer_Successfully()
    {
        // Arrange - already done by base class

        // Act & Assert - a message published to a queue can be read back
        await Asserting.That(System.RabbitMQ).RoundTripsAMessageThrough("test-queue-verification");
    }

    [Fact]
    public void XunitLogger_WritesToTestOutput_Successfully()
    {
        // Arrange - XunitLogger is internal, so we test it via the public API
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.AddXunitOutput(Output));
        var provider = services.BuildServiceProvider();
        var logger = provider.GetRequiredService<ILogger<IntegrationTestBaseTests>>();

        // Act & Assert - no exceptions thrown
        logger.LogInformation("Test information message");
        logger.LogWarning("Test warning message");
        var error = new Exception("Test exception");
        logger.LogError(error, "Test error message");
    }

    [Fact]
    public void LoggingTestExtensions_AddsXunitOutput_ToLoggingBuilder()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.AddXunitOutput(Output));
        var provider = services.BuildServiceProvider();

        // Act - resolving the logger throws when logging isn't configured
        var logger = provider.GetRequiredService<ILogger<IntegrationTestBaseTests>>();

        // Assert
        logger.LogInformation("✓ Logging infrastructure configured successfully");
    }

    [Fact]
    public void IntegrationTestBase_InitializeAsync_EnsuresContainersStarted()
    {
        // Arrange/Act - base class already called InitializeAsync

        // Assert - containers are started (connection strings populated)
        Asserting.That(System).HasStartedTheContainers();
    }

    [Fact]
    public async Task ContainerManager_HealthChecks_PreventConnectionFailures()
    {
        // Arrange - containers started with health checks in InitializeAsync

        // Act & Assert - immediate connection attempts succeed, without retry logic
        await Asserting.That(System.PostgreSQL).AnswersQueries();
        await Asserting.That(System.RabbitMQ).AcceptsConnections();
    }

    [Fact]
    public void ContainerManager_IsSingleton_AcrossMultipleCalls()
    {
        Asserting.That(ContainerManager.Instance).IsTheOnlyInstance();
    }

    [Fact]
    public async Task EnsureStartedAsync_IsIdempotent_WhenCalledMultipleTimes()
    {
        // Act & Assert - the 2nd and 3rd calls reuse the containers
        await Asserting.That(ContainerManager.Instance).StartsIdempotently(Output);
    }
}
