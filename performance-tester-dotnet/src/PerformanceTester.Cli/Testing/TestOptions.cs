using PerformanceTester.Cli.Configuration;
using PerformanceTester.DockerMonitoring.ValueObjects;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Orchestration;
using PerformanceTester.Orchestration.ValueObjects;
using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Cli.Testing;

/// <summary>
/// The test command's options, parsed into a <see cref="TestRequest"/>. Pure.
/// </summary>
internal static class TestOptions
{
    /// <summary>
    /// The configuration first, then each option in turn, into its value object; the first that isn't valid is the
    /// failure, and why. A container option that wasn't typed takes the configuration's container.
    /// </summary>
    public static Result<TestRequest, string> Parse(Result<AppConfiguration, string> configuration, TestOptionValues typed) =>
        from app in configuration.MapError(reason => $"Configuration error: {reason}")
        from test in Test(app, typed)
        select new TestRequest(app, test);

    private static Result<TestConfiguration, string> Test(AppConfiguration app, TestOptionValues typed) =>
        from eventCount in EventCount.Create(typed.Events)
        from apiWorkers in WorkerCount.Parse(typed.ApiWorkers)
        from apiDuration in ApiDuration.Parse(typed.ApiDuration)
        from servicePort in Port.Create(typed.Port)
        from warmupEvents in WarmupEventsCount.Parse(typed.WarmupEvents)
        from warmupApiCalls in WarmupApiCallsCount.Parse(typed.WarmupApiCalls)
        from databaseName in DatabaseName.Create(typed.Database)
        from inactivityTimeout in InactivityTimeout.Parse(typed.InactivityTimeout)
        from warmupInactivityTimeout in InactivityTimeout.Parse(typed.WarmupInactivityTimeout)
        from resultsFolder in ResultsOutputFolder.Create(typed.ResultsFolder)
        from rabbitMqContainer in typed.RabbitMqContainer.Match(
            some => RabbitMqContainerName.Parse(some.Value),
            none => new Result<RabbitMqContainerName, string>.Success(app.RabbitMqContainerName))
        from postgresContainer in typed.PostgresContainer.Match(
            some => PostgresContainerName.Parse(some.Value),
            none => new Result<PostgresContainerName, string>.Success(app.PostgresContainerName))
        from maxConsecutiveApiFailures in MaxConsecutiveFailures.Parse(typed.MaxApiFailures)
        select new TestConfiguration(
            eventCount,
            apiDuration,
            apiWorkers,
            servicePort,
            warmupEvents,
            warmupApiCalls,
            databaseName,
            resultsFolder,
            rabbitMqContainer,
            postgresContainer,
            inactivityTimeout,
            warmupInactivityTimeout,
            maxConsecutiveApiFailures);
}
