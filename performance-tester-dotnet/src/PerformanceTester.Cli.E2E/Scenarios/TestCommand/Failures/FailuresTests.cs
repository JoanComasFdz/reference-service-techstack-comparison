namespace PerformanceTester.Cli.E2E.Scenarios.TestCommand;

/// <summary>A test run against a reference service that isn't there or misbehaves: it fails, and says where.</summary>
public sealed class FailuresTests(ITestOutputHelper output) : BaseE2E(output)
{
    [Fact]
    public async Task ATestRunFailsWhenNoServiceListensOnItsPort()
    {
        // Given
        ReferenceService.IsNotRunning();

        // When
        await Terminal.PerformanceTester.RunAsync(
            new Command.Test(),
            new Option.Port(ReferenceService.Port),
            new Option.Database(ReferenceService.Database),
            new Option.ResultsFolder(ResultsFolder.Path));
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var folder = await ResultsFolder.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages).ShowsAnErrorStartingWith($"Setup failed: No service found on port {ReferenceService.Port}");
        Asserting.That(folder).HasNoReports();
        Asserting.That(exit).ExitedWith(new ExitStatus.TestFailed());
    }

    [Fact]
    public async Task ATestRunFailsInSetupWhenRabbitMqCannotBeReached()
    {
        // Given
        Terminal.Export(new EnvironmentVariable.RabbitMqPort(), "1");
        await ReferenceService.IsRunningAsync();

        // When
        await Terminal.PerformanceTester.RunAsync(
            new Command.Test(),
            new Option.Port(ReferenceService.Port),
            new Option.Database(ReferenceService.Database),
            new Option.ResultsFolder(ResultsFolder.Path));
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var folder = await ResultsFolder.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages).ShowsAnErrorStartingWith("Setup failed: RabbitMQ can't be reached");
        Asserting.That(folder).HasNoReports();
        Asserting.That(exit).ExitedWith(new ExitStatus.TestFailed());
    }

    [Fact]
    public async Task ATestRunFailsWhenTheServiceStopsAnsweringEvents()
    {
        // Given
        ReferenceService.AnswersOnlyTheFirstEvents(10);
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
            new Option.InactivityTimeout(TimeSpan.FromSeconds(3)),
            new Option.ResultsFolder(ResultsFolder.Path));
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages).ShowsAnErrorStartingWith("EventTest failed:");
        Asserting.That(exit).ExitedWith(new ExitStatus.TestFailed());
    }
}
