namespace PerformanceTester.Cli.E2E.Scenarios.TestCommand;

/// <summary>A full test run against a reference service: what it shows, what it writes, what it monitors.</summary>
public sealed class RunTests(ITestOutputHelper output) : BaseE2E(output)
{
    [Fact]
    public async Task ATestRunMeasuresTheReferenceServiceAndWritesItsReports()
    {
        // Given
        await ReferenceService.IsRunningAsync();

        // When
        var test = new Command.Test();
        var port = new Option.Port(ReferenceService.Port);
        var database = new Option.Database(ReferenceService.Database);
        var events = new Option.Events(50);
        var apiDuration = new Option.ApiDuration(TimeSpan.FromSeconds(2));
        var warmupEvents = new Option.WarmupEvents(10);
        var warmupApiCalls = new Option.WarmupApiCalls(2);
        var resultsFolder = new Option.ResultsFolder(ResultsFolder.Path);
        await Terminal.PerformanceTester.RunAsync(
            test, port, database, events, apiDuration, warmupEvents, warmupApiCalls, resultsFolder);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var configuration = await Terminal.PerformanceTester.ConfigurationTable.ReadAsync();
        var results = await Terminal.PerformanceTester.ResultsTable.ReadAsync();
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var folder = await ResultsFolder.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        var inactivityTimeout = new Option.InactivityTimeout(TimeSpan.FromMinutes(2));
        Asserting.That(configuration).ShowsTheSettings(
            events, apiDuration, port, database, resultsFolder, warmupEvents, warmupApiCalls, inactivityTimeout);
        Asserting.That(results)
            .ShowsAThroughputForEveryPhase()
            .ShowsEveryApiCallSucceeded();
        Asserting.That(messages).ShowsTheSuccess($"Reports saved to: {ResultsFolder.Path}");
        Asserting.That(folder).HasTheReportsOfOneTestRun();
        var success = new ExitStatus.Success();
        Asserting.That(exit).ExitedWith(success);
    }

    [Fact]
    public async Task ATestRunMonitorsTheRabbitMqAndPostgresContainers()
    {
        // Given
        await ReferenceService.IsRunningAsync();

        // When
        var test = new Command.Test();
        var port = new Option.Port(ReferenceService.Port);
        var database = new Option.Database(ReferenceService.Database);
        var events = new Option.Events(50);
        var apiDuration = new Option.ApiDuration(TimeSpan.FromSeconds(2));
        var warmupEvents = new Option.WarmupEvents(10);
        var warmupApiCalls = new Option.WarmupApiCalls(2);
        var resultsFolder = new Option.ResultsFolder(ResultsFolder.Path);
        await Terminal.PerformanceTester.RunAsync(
            test, port, database, events, apiDuration, warmupEvents, warmupApiCalls, resultsFolder);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var containers = await ResultsFolder.ReadContainerMetricsAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        var theTestRabbitMq = new Container.TheTestRabbitMq();
        var theTestPostgres = new Container.TheTestPostgres();
        Asserting.That(containers).MonitoredTheContainers(theTestRabbitMq, theTestPostgres);
        var success = new ExitStatus.Success();
        Asserting.That(exit).ExitedWith(success);
    }

    [Fact]
    public async Task TheContainerOptionsChooseTheContainersToMonitorOverTheEnvironment()
    {
        // Given
        var rabbitMqContainerVariable = new EnvironmentVariable.RabbitMqContainer();
        var missingContainer = new Container.Missing().ToShownText();
        Terminal.Export(rabbitMqContainerVariable, missingContainer);
        var postgresContainerVariable = new EnvironmentVariable.PostgresContainer();
        Terminal.Export(postgresContainerVariable, missingContainer);
        await ReferenceService.IsRunningAsync();

        // When
        var test = new Command.Test();
        var port = new Option.Port(ReferenceService.Port);
        var database = new Option.Database(ReferenceService.Database);
        var events = new Option.Events(50);
        var apiDuration = new Option.ApiDuration(TimeSpan.FromSeconds(2));
        var warmupEvents = new Option.WarmupEvents(10);
        var warmupApiCalls = new Option.WarmupApiCalls(2);
        var resultsFolder = new Option.ResultsFolder(ResultsFolder.Path);
        var theTestRabbitMq = new Container.TheTestRabbitMq();
        var rabbitMqContainer = new Option.RabbitMqContainer(theTestRabbitMq);
        var theTestPostgres = new Container.TheTestPostgres();
        var postgresContainer = new Option.PostgresContainer(theTestPostgres);
        await Terminal.PerformanceTester.RunAsync(
            test,
            port,
            database,
            events,
            apiDuration,
            warmupEvents,
            warmupApiCalls,
            resultsFolder,
            rabbitMqContainer,
            postgresContainer);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var containers = await ResultsFolder.ReadContainerMetricsAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(containers).MonitoredTheContainers(theTestRabbitMq, theTestPostgres);
        var success = new ExitStatus.Success();
        Asserting.That(exit).ExitedWith(success);
    }

    [Fact]
    public async Task AnApiThatKeepsFailingCutsTheApiLoadTestShortWithAWarningAndExitsAsPartial()
    {
        // Given
        ReferenceService.FailsEveryApiCall();
        await ReferenceService.IsRunningAsync();

        // When
        var test = new Command.Test();
        var port = new Option.Port(ReferenceService.Port);
        var database = new Option.Database(ReferenceService.Database);
        var events = new Option.Events(50);
        var apiDuration = new Option.ApiDuration(TimeSpan.FromSeconds(30));
        var warmupEvents = new Option.WarmupEvents(10);
        var warmupApiCalls = new Option.WarmupApiCalls(0);
        var maxApiFailures = new Option.MaxApiFailures(3);
        var resultsFolder = new Option.ResultsFolder(ResultsFolder.Path);
        await Terminal.PerformanceTester.RunAsync(
            test, port, database, events, apiDuration, warmupEvents, warmupApiCalls, maxApiFailures, resultsFolder);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        // The run still completes: its reports record the abort, and its API numbers are partial, so it exits 4.
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var folder = await ResultsFolder.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages)
            .ShowsTheWarning("API load test aborted after 3 consecutive failed requests")
            .ShowsTheSuccess($"Reports saved to: {ResultsFolder.Path}");
        Asserting.That(folder).HasTheReportsOfOneTestRun();
        var partial = new ExitStatus.Partial();
        Asserting.That(exit).ExitedWith(partial);
    }
}
