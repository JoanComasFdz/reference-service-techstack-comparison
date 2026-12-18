namespace PerformanceTester.Cli.E2E.Scenarios.TestCommand;

/// <summary>The test command's options: a value it can't use is rejected before anything runs.</summary>
public sealed class ValidationTests(ITestOutputHelper output) : BaseE2E(output)
{
    [Fact]
    public async Task ANegativeEventCountIsRejected()
    {
        // When
        await Terminal.PerformanceTester.RunAsync(new Command.Test(), new Option.Events(-5));
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages)
            .ShowsTheError("Event count cannot be negative (got: -5)")
            .ShowsNoLoggedError();
        Asserting.That(exit).ExitedWith(new ExitStatus.Rejected());
    }

    [Fact]
    public async Task AnApiDurationThatIsNotADurationIsRejected()
    {
        // When
        await Terminal.PerformanceTester.RunAsync(new Command.Test(), new Option.Unlisted("--api-duration", "banana"));
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages)
            .ShowsTheError("Invalid API duration format: 'banana'. Expected format: <number><unit> (e.g., 30s, 5m, 2h)")
            .ShowsNoLoggedError();
        Asserting.That(exit).ExitedWith(new ExitStatus.Rejected());
    }

    [Fact]
    public async Task AnApiDurationTooLongForTheClockIsRejected()
    {
        // When
        await Terminal.PerformanceTester.RunAsync(new Command.Test(), new Option.Unlisted("--api-duration", "999999999h"));
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages)
            .ShowsTheError("Invalid API duration: '999999999h' is too long")
            .ShowsNoLoggedError();
        Asserting.That(exit).ExitedWith(new ExitStatus.Rejected());
    }

    [Fact]
    public async Task MoreWarmupEventsThanTheHelpAllowsAreRejected()
    {
        // When
        await Terminal.PerformanceTester.RunAsync(new Command.Test(), new Option.WarmupEvents(20_000));
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages)
            .ShowsTheError("Warmup event count must be between 0 and 10000 (got: 20000)")
            .ShowsNoLoggedError();
        Asserting.That(exit).ExitedWith(new ExitStatus.Rejected());
    }

    [Fact]
    public async Task APortOutOfRangeIsRejected()
    {
        // When
        await Terminal.PerformanceTester.RunAsync(new Command.Test(), new Option.Port(70_000));
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages)
            .ShowsTheError("Port must be between 1 and 65535 (got: 70000)")
            .ShowsNoLoggedError();
        Asserting.That(exit).ExitedWith(new ExitStatus.Rejected());
    }
}
