using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Orchestration.ValueObjects;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Orchestration.IntegrationTests.Infrastructure;

/// <summary>
/// Fluent builder for creating TestConfiguration instances.
/// Provides sensible defaults for all parameters.
/// Tests only specify the parameters they need to override.
/// </summary>
public class TestConfigurationBuilder
{
    private int _eventCount = 100;
    private TimeSpan _apiDuration = TimeSpan.FromSeconds(10);
    private int _apiWorkers = 1;
    private int _servicePort = 8093;
    private string _databaseName = OrchestrationSystem.IntegrationTestDatabaseName;
    private string _resultsFolder = "./test-results";
    private string _rabbitMqContainerName = "performance-tester-rabbitmq";
    private string _postgresContainerName = "performance-tester-postgres";
    private TimeSpan _inactivityTimeout = TimeSpan.FromSeconds(120);
    private int _warmupEventCount = 50;
    private int _warmupApiCallCount = 5;
    private TimeSpan _warmupInactivityTimeout = TimeSpan.FromSeconds(30);
    private int _maxConsecutiveApiFailures = 3;

    public TestConfigurationBuilder WithEventCount(int eventCount)
    {
        _eventCount = eventCount;
        return this;
    }

    public TestConfigurationBuilder WithApiDuration(TimeSpan apiDuration)
    {
        _apiDuration = apiDuration;
        return this;
    }

    public TestConfigurationBuilder WithApiWorkers(int apiWorkers)
    {
        _apiWorkers = apiWorkers;
        return this;
    }

    public TestConfigurationBuilder WithServicePort(int servicePort)
    {
        _servicePort = servicePort;
        return this;
    }

    public TestConfigurationBuilder WithDatabaseName(string databaseName)
    {
        _databaseName = databaseName;
        return this;
    }

    public TestConfigurationBuilder WithResultsFolder(string resultsFolder)
    {
        _resultsFolder = resultsFolder;
        return this;
    }

    public TestConfigurationBuilder WithRabbitMqContainerName(string rabbitMqContainerName)
    {
        _rabbitMqContainerName = rabbitMqContainerName;
        return this;
    }

    public TestConfigurationBuilder WithPostgresContainerName(string postgresContainerName)
    {
        _postgresContainerName = postgresContainerName;
        return this;
    }

    public TestConfigurationBuilder WithInactivityTimeout(TimeSpan inactivityTimeout)
    {
        _inactivityTimeout = inactivityTimeout;
        return this;
    }

    public TestConfigurationBuilder WithWarmupEventCount(int warmupEventCount)
    {
        _warmupEventCount = warmupEventCount;
        return this;
    }

    public TestConfigurationBuilder WithWarmupApiCallCount(int warmupApiCallCount)
    {
        _warmupApiCallCount = warmupApiCallCount;
        return this;
    }

    public TestConfigurationBuilder WithWarmupInactivityTimeout(TimeSpan warmupInactivityTimeout)
    {
        _warmupInactivityTimeout = warmupInactivityTimeout;
        return this;
    }

    public TestConfigurationBuilder WithMaxConsecutiveApiFailures(int maxConsecutiveApiFailures)
    {
        _maxConsecutiveApiFailures = maxConsecutiveApiFailures;
        return this;
    }

    public TestConfiguration Build()
    {
        var rabbitMqContainerName = RabbitMqContainerName.Parse(_rabbitMqContainerName).OrThrow();
        var postgresContainerName = PostgresContainerName.Parse(_postgresContainerName).OrThrow();
        var eventCount = EventCount.Create(_eventCount).OrThrow();
        var apiDuration = ApiDuration.Parse(Seconds(_apiDuration)).OrThrow();
        var apiWorkers = WorkerCount.Parse(_apiWorkers).OrThrow();
        var servicePort = Port.Create(_servicePort).OrThrow();
        var databaseName = DatabaseName.Create(_databaseName).OrThrow();
        var inactivityTimeout = InactivityTimeout.Parse(Seconds(_inactivityTimeout)).OrThrow();
        var warmupEventCount = WarmupEventsCount.Parse(_warmupEventCount).OrThrow();
        var warmupApiCallCount = WarmupApiCallsCount.Parse(_warmupApiCallCount).OrThrow();
        var warmupInactivityTimeout = InactivityTimeout.Parse(Seconds(_warmupInactivityTimeout)).OrThrow();
        var resultsFolder = ResultsOutputFolder.Create(_resultsFolder).OrThrow();
        var maxConsecutiveApiFailures = MaxConsecutiveFailures.Parse(_maxConsecutiveApiFailures).OrThrow();
        return new TestConfiguration(
            EventCount: eventCount,
            ApiDuration: apiDuration,
            ApiWorkers: apiWorkers,
            ServicePort: servicePort,
            DatabaseName: databaseName,
            InactivityTimeout: inactivityTimeout,
            WarmupEventCount: warmupEventCount,
            WarmupApiCallCount: warmupApiCallCount,
            WarmupInactivityTimeout: warmupInactivityTimeout,
            ResultsFolder: resultsFolder,
            RabbitMqContainerName: rabbitMqContainerName,
            PostgresContainerName: postgresContainerName,
            MaxConsecutiveApiFailures: maxConsecutiveApiFailures);
    }

    /// <summary>The duration as the CLI takes it, in whole seconds (<c>30s</c>).</summary>
    private static string Seconds(TimeSpan duration) => $"{(long)duration.TotalSeconds}s";
}
