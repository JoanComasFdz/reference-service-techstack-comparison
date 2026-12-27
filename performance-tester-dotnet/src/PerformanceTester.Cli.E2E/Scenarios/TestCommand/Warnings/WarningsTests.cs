namespace PerformanceTester.Cli.E2E.Scenarios.TestCommand;

/// <summary>A run that completes, but whose figures the user should know more about: a [WARN] line says why.</summary>
public sealed class WarningsTests(ITestOutputHelper output) : BaseE2E(output)
{
    [Fact]
    public async Task UserIsWarnedTheRunWontBeRanked_AgainstAServiceThatDoesNotStoreItsEvents()
    {
        // Given
        ReferenceService.AnswersWithoutStoring();
        await ReferenceService.IsRunningAsync();

        // When
        var test = new Command.Test();
        var port = new Option.Port(ReferenceService.Port);
        var database = new Option.Database(ReferenceService.Database);
        var events = new Option.Events(50);
        var apiDuration = new Option.ApiDuration(TimeSpan.FromSeconds(2));
        var warmupEvents = new Option.WarmupEvents(10);
        var warmupApiCalls = new Option.WarmupApiCalls(0);
        var maxApiFailures = new Option.MaxApiFailures(3);
        var resultsFolder = new Option.ResultsFolder(ResultsFolder.Path);
        await Terminal.PerformanceTester.RunAsync(
            test, port, database, events, apiDuration, warmupEvents, warmupApiCalls, maxApiFailures, resultsFolder);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        // With nothing stored, its reads answer 404, as a real service's would: the read API test is aborted too.
        var messages = Terminal.PerformanceTester.Messages.Read();
        var folder = ResultsFolder.Read();
        var exit = Terminal.PerformanceTester.Exit.Read();
        Asserting.That(messages)
            .ShowsTheWarning("The service stored 0 rows for 50 events: the comparison won't rank this run")
            .ShowsTheWarning("API test aborted after 3 consecutive failed requests")
            .ShowsTheSuccess($"Reports saved to: {ResultsFolder.Path}")
            .ShowsNoOtherWarning(
                "The service stored 0 rows for 50 events: the comparison won't rank this run",
                "API test aborted after 3 consecutive failed requests")
            .ShowsNoError();
        Asserting.That(folder).HasTheReportsOfOneTestRun();
        var partial = new ExitStatus.Partial();
        Asserting.That(exit).ExitedWith(partial);
    }

    [Fact]
    public async Task UserIsWarnedTheCpuFiguresAreCoarse_AfterAnEventTestOfTenEvents()
    {
        // Given
        await ReferenceService.IsRunningAsync();

        // When
        var test = new Command.Test();
        var port = new Option.Port(ReferenceService.Port);
        var database = new Option.Database(ReferenceService.Database);
        var events = new Option.Events(10);
        var apiDuration = new Option.ApiDuration(TimeSpan.FromSeconds(2));
        var warmupEvents = new Option.WarmupEvents(10);
        var warmupApiCalls = new Option.WarmupApiCalls(2);
        var resultsFolder = new Option.ResultsFolder(ResultsFolder.Path);
        await Terminal.PerformanceTester.RunAsync(
            test, port, database, events, apiDuration, warmupEvents, warmupApiCalls, resultsFolder);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        // Ten events take the service far less than the 100 steps of the CPU clock (1 s at 10 ms) a fine figure needs.
        var messages = Terminal.PerformanceTester.Messages.Read();
        var exit = Terminal.PerformanceTester.Exit.Read();
        Asserting.That(messages)
            .ShowsAWarningStartingWith("Event test: the service's CPU time is only ")
            .ShowsNoError();
        var success = new ExitStatus.Success();
        Asserting.That(exit).ExitedWith(success);
    }
}
