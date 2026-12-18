namespace PerformanceTester.Cli.E2E.Scenarios.Usage;

/// <summary>"--help": what the tool and each command tell the user about themselves.</summary>
public sealed class HelpTests(ITestOutputHelper output) : BaseE2E(output)
{
    [Fact]
    public async Task TheToolDescribesItselfAndListsItsCommands()
    {
        // When
        await Terminal.PerformanceTester.RunAsync(new Option.Help());
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var help = await Terminal.PerformanceTester.Help.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(help)
            .Describes("Performance testing tool for microservice comparison")
            .ListsTheCommands(new Command.Test(), new Command.Compare());
        Asserting.That(exit).ExitedWith(new ExitStatus.Success());
    }

    [Fact]
    public async Task TheHelpIsInEnglishOnAGermanMachine()
    {
        // Given
        Terminal.Export(new EnvironmentVariable.Locale(), "de_DE.UTF-8");

        // When
        await Terminal.PerformanceTester.RunAsync(new Command.Compare(), new Option.Help());
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var help = await Terminal.PerformanceTester.Help.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(help).ListsTheOptionsWithTheirDefaults(new Option.Folder("./test-results"), new Option.Help());
        Asserting.That(exit).ExitedWith(new ExitStatus.Success());
    }

    [Fact]
    public async Task TheTestCommandListsItsOptionsWithTheirDefaults()
    {
        // When
        await Terminal.PerformanceTester.RunAsync(new Command.Test(), new Option.Help());
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var help = await Terminal.PerformanceTester.Help.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(help).ListsTheOptionsWithTheirDefaults(
            new Option.Events(10_000),
            new Option.ApiDuration(TimeSpan.FromSeconds(30)),
            new Option.ApiWorkers(1),
            new Option.Port(8080),
            new Option.Database("defaultdb"),
            new Option.ResultsFolder("./test-results"),
            new Option.WarmupEvents(200),
            new Option.WarmupApiCalls(10),
            new Option.InactivityTimeout(TimeSpan.FromMinutes(2)),
            new Option.WarmupInactivityTimeout(TimeSpan.FromSeconds(30)),
            new Option.MaxApiFailures(3),
            new Option.Help());
        Asserting.That(exit).ExitedWith(new ExitStatus.Success());
    }

    [Fact]
    public async Task TheCompareCommandListsItsFolderWithItsDefault()
    {
        // When
        await Terminal.PerformanceTester.RunAsync(new Command.Compare(), new Option.Help());
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var help = await Terminal.PerformanceTester.Help.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(help).ListsTheOptionsWithTheirDefaults(new Option.Folder("./test-results"), new Option.Help());
        Asserting.That(exit).ExitedWith(new ExitStatus.Success());
    }

    [Fact]
    public async Task AnUnknownCommandIsRejectedWithTheToolsHelp()
    {
        // When
        await Terminal.PerformanceTester.RunAsync(new Command.Unlisted("bogus"));
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var help = await Terminal.PerformanceTester.Help.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(help).ListsTheCommands(new Command.Test(), new Command.Compare());
        Asserting.That(exit).ExitedWith(new ExitStatus.Rejected());
    }
}
