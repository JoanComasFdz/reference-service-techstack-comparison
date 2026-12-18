namespace PerformanceTester.Cli.E2E.Scenarios.Usage;

/// <summary>"--help": what the tool and each command tell the user about themselves.</summary>
public sealed class HelpTests(ITestOutputHelper output) : BaseE2E(output)
{
    [Fact]
    public async Task TheToolDescribesItselfAndListsItsCommands()
    {
        // When
        var helpOption = new Option.Help();
        await Terminal.PerformanceTester.RunAsync(helpOption);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var help = await Terminal.PerformanceTester.Help.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        var test = new Command.Test();
        var compare = new Command.Compare();
        Asserting.That(help)
            .Describes("Performance testing tool for microservice comparison")
            .ListsTheCommands(test, compare);
        var success = new ExitStatus.Success();
        Asserting.That(exit).ExitedWith(success);
    }

    [Fact]
    public async Task TheHelpIsInEnglishOnAGermanMachine()
    {
        // Given
        var locale = new EnvironmentVariable.Locale();
        Terminal.Export(locale, "de_DE.UTF-8");

        // When
        var compare = new Command.Compare();
        var helpOption = new Option.Help();
        await Terminal.PerformanceTester.RunAsync(compare, helpOption);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var help = await Terminal.PerformanceTester.Help.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        var folder = new Option.Folder("./test-results");
        Asserting.That(help).ListsTheOptionsWithTheirDefaults(folder, helpOption);
        var success = new ExitStatus.Success();
        Asserting.That(exit).ExitedWith(success);
    }

    [Fact]
    public async Task TheTestCommandListsItsOptionsWithTheirDefaults()
    {
        // When
        var test = new Command.Test();
        var helpOption = new Option.Help();
        await Terminal.PerformanceTester.RunAsync(test, helpOption);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var help = await Terminal.PerformanceTester.Help.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        var events = new Option.Events(10_000);
        var apiDuration = new Option.ApiDuration(TimeSpan.FromSeconds(30));
        var apiWorkers = new Option.ApiWorkers(1);
        var port = new Option.Port(8080);
        var database = new Option.Database("defaultdb");
        var resultsFolder = new Option.ResultsFolder("./test-results");
        var warmupEvents = new Option.WarmupEvents(200);
        var warmupApiCalls = new Option.WarmupApiCalls(10);
        var inactivityTimeout = new Option.InactivityTimeout(TimeSpan.FromMinutes(2));
        var warmupInactivityTimeout = new Option.WarmupInactivityTimeout(TimeSpan.FromSeconds(30));
        var maxApiFailures = new Option.MaxApiFailures(3);
        Asserting.That(help).ListsTheOptionsWithTheirDefaults(
            events,
            apiDuration,
            apiWorkers,
            port,
            database,
            resultsFolder,
            warmupEvents,
            warmupApiCalls,
            inactivityTimeout,
            warmupInactivityTimeout,
            maxApiFailures,
            helpOption);
        var success = new ExitStatus.Success();
        Asserting.That(exit).ExitedWith(success);
    }

    [Fact]
    public async Task TheCompareCommandListsItsFolderWithItsDefault()
    {
        // When
        var compare = new Command.Compare();
        var helpOption = new Option.Help();
        await Terminal.PerformanceTester.RunAsync(compare, helpOption);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var help = await Terminal.PerformanceTester.Help.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        var folder = new Option.Folder("./test-results");
        Asserting.That(help).ListsTheOptionsWithTheirDefaults(folder, helpOption);
        var success = new ExitStatus.Success();
        Asserting.That(exit).ExitedWith(success);
    }

    [Fact]
    public async Task AnUnknownCommandIsRejectedWithTheToolsHelp()
    {
        // When
        var bogus = new Command.Unlisted("bogus");
        await Terminal.PerformanceTester.RunAsync(bogus);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var help = await Terminal.PerformanceTester.Help.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        var test = new Command.Test();
        var compare = new Command.Compare();
        Asserting.That(help).ListsTheCommands(test, compare);
        var rejected = new ExitStatus.Rejected();
        Asserting.That(exit).ExitedWith(rejected);
    }
}
