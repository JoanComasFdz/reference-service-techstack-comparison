namespace PerformanceTester.Cli.E2E.Scenarios.TestCommand;

/// <summary>The test command's options: a value it can't use is rejected before anything runs.</summary>
public sealed class ValidationTests(ITestOutputHelper output) : BaseE2E(output)
{
    [Fact]
    public async Task UserIsToldADatabaseIsRequired_AfterLeavingItOut()
    {
        // When
        var test = new Command.Test();
        var port = new Option.Port(ReferenceService.Port);
        await Terminal.PerformanceTester.RunAsync(test, port);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages)
            .ShowsTheError("--database is required: the PostgreSQL database of the service under test (for example go_db)")
            .ShowsNoLoggedError();
        var rejected = new ExitStatus.Rejected();
        Asserting.That(exit).ExitedWith(rejected);
    }

    [Fact]
    public async Task UserIsToldTheEventCountIsWrong_AfterTypingANegativeOne()
    {
        // When
        var test = new Command.Test();
        var events = new Option.Events(-5);
        await Terminal.PerformanceTester.RunAsync(test, events);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages)
            .ShowsTheError("Event count cannot be negative (got: -5)")
            .ShowsNoLoggedError();
        var rejected = new ExitStatus.Rejected();
        Asserting.That(exit).ExitedWith(rejected);
    }

    [Fact]
    public async Task UserIsToldTheApiDurationIsWrong_AfterTypingSomethingThatIsNotADuration()
    {
        // When
        var test = new Command.Test();
        var apiDuration = new Option.Unlisted("--api-duration", "banana");
        await Terminal.PerformanceTester.RunAsync(test, apiDuration);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages)
            .ShowsTheError("Invalid API duration format: 'banana'. Expected format: <number><unit> (e.g., 30s, 5m, 2h)")
            .ShowsNoLoggedError();
        var rejected = new ExitStatus.Rejected();
        Asserting.That(exit).ExitedWith(rejected);
    }

    [Fact]
    public async Task UserIsToldTheApiDurationIsWrong_AfterTypingOneTooLongForTheClock()
    {
        // When
        var test = new Command.Test();
        var apiDuration = new Option.Unlisted("--api-duration", "999999999h");
        await Terminal.PerformanceTester.RunAsync(test, apiDuration);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages)
            .ShowsTheError("Invalid API duration: '999999999h' is too long")
            .ShowsNoLoggedError();
        var rejected = new ExitStatus.Rejected();
        Asserting.That(exit).ExitedWith(rejected);
    }

    [Fact]
    public async Task UserIsToldTheApiDurationIsWrongBeforeAnythingRuns_AfterTypingZero()
    {
        // When
        var test = new Command.Test();
        var port = new Option.Port(ReferenceService.Port);
        var database = new Option.Database(ReferenceService.Database);
        var apiDuration = new Option.Unlisted("--api-duration", "0s");
        await Terminal.PerformanceTester.RunAsync(test, port, database, apiDuration);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages)
            .ShowsTheError("Invalid API duration: '0s' is too short")
            .ShowsNoLoggedError();
        var rejected = new ExitStatus.Rejected();
        Asserting.That(exit).ExitedWith(rejected);
    }

    [Fact]
    public async Task UserIsToldEveryMistakeAtOnce_AfterMakingSeveral()
    {
        // When
        var test = new Command.Test();
        var events = new Option.Events(-5);
        var port = new Option.Port(70_000);
        await Terminal.PerformanceTester.RunAsync(test, events, port);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages)
            .ShowsTheError("Event count cannot be negative (got: -5)")
            .ShowsTheError("Port must be between 1 and 65535 (got: 70000)")
            .ShowsTheError("--database is required: the PostgreSQL database of the service under test (for example go_db)")
            .ShowsNoLoggedError();
        var rejected = new ExitStatus.Rejected();
        Asserting.That(exit).ExitedWith(rejected);
    }

    [Fact]
    public async Task UserIsToldTheWarmupEventsAreTooMany_AfterTypingMoreThanTheHelpAllows()
    {
        // When
        var test = new Command.Test();
        var warmupEvents = new Option.WarmupEvents(200_000);
        await Terminal.PerformanceTester.RunAsync(test, warmupEvents);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages)
            .ShowsTheError("Warmup event count must be between 0 and 100000 (got: 200000)")
            .ShowsNoLoggedError();
        var rejected = new ExitStatus.Rejected();
        Asserting.That(exit).ExitedWith(rejected);
    }

    [Fact]
    public async Task UserIsToldThePortIsWrong_AfterTypingOneOutOfRange()
    {
        // When
        var test = new Command.Test();
        var port = new Option.Port(70_000);
        await Terminal.PerformanceTester.RunAsync(test, port);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages)
            .ShowsTheError("Port must be between 1 and 65535 (got: 70000)")
            .ShowsNoLoggedError();
        var rejected = new ExitStatus.Rejected();
        Asserting.That(exit).ExitedWith(rejected);
    }
}
