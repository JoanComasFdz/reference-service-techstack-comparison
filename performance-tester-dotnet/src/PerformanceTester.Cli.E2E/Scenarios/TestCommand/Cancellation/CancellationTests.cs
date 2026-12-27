namespace PerformanceTester.Cli.E2E.Scenarios.TestCommand;

/// <summary>Ctrl+C during a test run: the CLI stops, disconnects and says the test was cancelled.</summary>
public sealed class CancellationTests(ITestOutputHelper output) : BaseE2E(output)
{
    [Fact]
    public async Task UserIsToldTheTestWasCancelled_AfterPressingCtrlCDuringTheApiTest()
    {
        // Given
        await ReferenceService.IsRunningAsync();

        // When
        var test = new Command.Test();
        var port = new Option.Port(ReferenceService.Port);
        var database = new Option.Database(ReferenceService.Database);
        var events = new Option.Events(50);
        var apiDuration = new Option.ApiDuration(TimeSpan.FromSeconds(60));
        var warmupEvents = new Option.WarmupEvents(10);
        var warmupApiCalls = new Option.WarmupApiCalls(2);
        var resultsFolder = new Option.ResultsFolder(ResultsFolder.Path);
        await Terminal.PerformanceTester.RunAsync(
            test, port, database, events, apiDuration, warmupEvents, warmupApiCalls, resultsFolder);
        await Terminal.PerformanceTester.WaitUntilTheApiTestRunsAsync();
        Terminal.PerformanceTester.PressCtrlC();
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        // Teardown only closes the connections, which the terminal doesn't show: the CLI ending with 130, well before
        // its 60 s API test would, is what the user sees of it.
        var messages = Terminal.PerformanceTester.Messages.Read();
        var folder = ResultsFolder.Read();
        var exit = Terminal.PerformanceTester.Exit.Read();
        Asserting.That(messages)
            .ShowsTheWarning("Test cancelled by user")
            .ShowsNoOtherWarning("Test cancelled by user")
            .ShowsNoError();
        Asserting.That(folder).HasNoReports();
        var cancelled = new ExitStatus.Cancelled();
        Asserting.That(exit).ExitedWith(cancelled);
    }
}
