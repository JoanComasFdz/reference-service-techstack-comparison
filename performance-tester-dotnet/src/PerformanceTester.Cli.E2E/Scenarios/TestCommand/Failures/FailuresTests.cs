namespace PerformanceTester.Cli.E2E.Scenarios.TestCommand;

/// <summary>A test run against a reference service that isn't there or misbehaves: it fails, and says where.</summary>
public sealed class FailuresTests(ITestOutputHelper output) : BaseE2E(output)
{
    [Fact]
    public async Task UserIsToldTheRunFailed_OnAPortNoServiceListensOn()
    {
        // Given
        ReferenceService.IsNotRunning();

        // When
        var test = new Command.Test();
        var port = new Option.Port(ReferenceService.Port);
        var database = new Option.Database(ReferenceService.Database);
        var resultsFolder = new Option.ResultsFolder(ResultsFolder.Path);
        await Terminal.PerformanceTester.RunAsync(test, port, database, resultsFolder);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var folder = await ResultsFolder.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages).ShowsAnErrorStartingWith($"Setup failed: No service found on port {ReferenceService.Port}");
        Asserting.That(folder).HasNoReports();
        var testFailed = new ExitStatus.TestFailed();
        Asserting.That(exit).ExitedWith(testFailed);
    }

    [Fact]
    public async Task UserIsToldTheRunFailedInSetup_WithoutRabbitMq()
    {
        // Given
        var rabbitMqPort = new EnvironmentVariable.RabbitMqPort();
        Terminal.Export(rabbitMqPort, "1");
        await ReferenceService.IsRunningAsync();

        // When
        var test = new Command.Test();
        var port = new Option.Port(ReferenceService.Port);
        var database = new Option.Database(ReferenceService.Database);
        var resultsFolder = new Option.ResultsFolder(ResultsFolder.Path);
        await Terminal.PerformanceTester.RunAsync(test, port, database, resultsFolder);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var folder = await ResultsFolder.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages).ShowsAnErrorStartingWith("Setup failed: RabbitMQ can't be reached");
        Asserting.That(folder).HasNoReports();
        var testFailed = new ExitStatus.TestFailed();
        Asserting.That(exit).ExitedWith(testFailed);
    }

    [Fact]
    public async Task UserIsToldTheRunFailed_AfterTheServiceStopsAnsweringEvents()
    {
        // Given
        ReferenceService.AnswersOnlyTheFirstEvents(10);
        await ReferenceService.IsRunningAsync();

        // When
        var test = new Command.Test();
        var port = new Option.Port(ReferenceService.Port);
        var database = new Option.Database(ReferenceService.Database);
        var events = new Option.Events(50);
        var apiDuration = new Option.ApiDuration(TimeSpan.FromSeconds(2));
        var warmupEvents = new Option.WarmupEvents(10);
        var warmupApiCalls = new Option.WarmupApiCalls(2);
        var inactivityTimeout = new Option.InactivityTimeout(TimeSpan.FromSeconds(3));
        var resultsFolder = new Option.ResultsFolder(ResultsFolder.Path);
        await Terminal.PerformanceTester.RunAsync(
            test, port, database, events, apiDuration, warmupEvents, warmupApiCalls, inactivityTimeout, resultsFolder);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages).ShowsAnErrorStartingWith("EventTest failed:");
        var testFailed = new ExitStatus.TestFailed();
        Asserting.That(exit).ExitedWith(testFailed);
    }
}
