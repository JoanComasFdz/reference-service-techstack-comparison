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
        await Terminal.PerformanceTester.RunAsync(
            new Command.Test(),
            new Option.Port(ReferenceService.Port),
            new Option.Database(ReferenceService.Database),
            new Option.Events(50),
            new Option.ApiDuration(TimeSpan.FromSeconds(2)),
            new Option.WarmupEvents(10),
            new Option.WarmupApiCalls(2),
            new Option.ResultsFolder(ResultsFolder.Path));
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var configuration = await Terminal.PerformanceTester.ConfigurationTable.ReadAsync();
        var results = await Terminal.PerformanceTester.ResultsTable.ReadAsync();
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var folder = await ResultsFolder.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(configuration).ShowsTheSettings(
            new Option.Events(50),
            new Option.ApiDuration(TimeSpan.FromSeconds(2)),
            new Option.Port(ReferenceService.Port),
            new Option.Database(ReferenceService.Database),
            new Option.ResultsFolder(ResultsFolder.Path),
            new Option.WarmupEvents(10),
            new Option.WarmupApiCalls(2),
            new Option.InactivityTimeout(TimeSpan.FromMinutes(2)));
        Asserting.That(results)
            .ShowsAThroughputForEveryPhase()
            .ShowsEveryApiCallSucceeded();
        Asserting.That(messages).ShowsTheSuccess($"Reports saved to: {ResultsFolder.Path}");
        Asserting.That(folder).HasTheReportsOfOneTestRun();
        Asserting.That(exit).ExitedWith(new ExitStatus.Success());
    }

    [Fact]
    public async Task ATestRunMonitorsTheRabbitMqAndPostgresContainers()
    {
        // Given
        await ReferenceService.IsRunningAsync();

        // When
        await Terminal.PerformanceTester.RunAsync(
            new Command.Test(),
            new Option.Port(ReferenceService.Port),
            new Option.Database(ReferenceService.Database),
            new Option.Events(50),
            new Option.ApiDuration(TimeSpan.FromSeconds(2)),
            new Option.WarmupEvents(10),
            new Option.WarmupApiCalls(2),
            new Option.ResultsFolder(ResultsFolder.Path));
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var containers = await ResultsFolder.ReadContainerMetricsAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(containers).MonitoredTheContainers(new Container.TheTestRabbitMq(), new Container.TheTestPostgres());
        Asserting.That(exit).ExitedWith(new ExitStatus.Success());
    }

    [Fact]
    public async Task TheContainerOptionsChooseTheContainersToMonitorOverTheEnvironment()
    {
        // Given
        Terminal.Export(new EnvironmentVariable.RabbitMqContainer(), new Container.Missing().ToShownText());
        Terminal.Export(new EnvironmentVariable.PostgresContainer(), new Container.Missing().ToShownText());
        await ReferenceService.IsRunningAsync();

        // When
        await Terminal.PerformanceTester.RunAsync(
            new Command.Test(),
            new Option.Port(ReferenceService.Port),
            new Option.Database(ReferenceService.Database),
            new Option.Events(50),
            new Option.ApiDuration(TimeSpan.FromSeconds(2)),
            new Option.WarmupEvents(10),
            new Option.WarmupApiCalls(2),
            new Option.ResultsFolder(ResultsFolder.Path),
            new Option.RabbitMqContainer(new Container.TheTestRabbitMq()),
            new Option.PostgresContainer(new Container.TheTestPostgres()));
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var containers = await ResultsFolder.ReadContainerMetricsAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(containers).MonitoredTheContainers(new Container.TheTestRabbitMq(), new Container.TheTestPostgres());
        Asserting.That(exit).ExitedWith(new ExitStatus.Success());
    }

    [Fact]
    public async Task AnApiThatKeepsFailingCutsTheApiLoadTestShortWithAWarning()
    {
        // Given
        ReferenceService.FailsEveryApiCall();
        await ReferenceService.IsRunningAsync();

        // When
        await Terminal.PerformanceTester.RunAsync(
            new Command.Test(),
            new Option.Port(ReferenceService.Port),
            new Option.Database(ReferenceService.Database),
            new Option.Events(50),
            new Option.ApiDuration(TimeSpan.FromSeconds(30)),
            new Option.WarmupEvents(10),
            new Option.WarmupApiCalls(0),
            new Option.MaxApiFailures(3),
            new Option.ResultsFolder(ResultsFolder.Path));
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        // The run still completes: its reports record the abort, and its API numbers are partial.
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var folder = await ResultsFolder.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages)
            .ShowsTheWarning("API load test aborted after 3 consecutive failed requests")
            .ShowsTheSuccess($"Reports saved to: {ResultsFolder.Path}");
        Asserting.That(folder).HasTheReportsOfOneTestRun();
        Asserting.That(exit).ExitedWith(new ExitStatus.Success());
    }
}
