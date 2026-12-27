namespace PerformanceTester.Cli.E2E.Scenarios.CompareCommand;

/// <summary>compare: one summary of every test run in a results folder.</summary>
public sealed class CompareTests(ITestOutputHelper output) : BaseE2E(output)
{
    [Fact]
    public async Task UserGetsAComparisonSummary_AfterComparingTestRuns()
    {
        // Given
        ResultsFolder.HasTheReportsOfATestRun();

        // When
        var compare = new Command.Compare();
        var folderOption = new Option.Folder(ResultsFolder.Path);
        await Terminal.PerformanceTester.RunAsync(compare, folderOption);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = Terminal.PerformanceTester.Messages.Read();
        var folder = ResultsFolder.Read();
        var exit = Terminal.PerformanceTester.Exit.Read();
        Asserting.That(messages)
            .ShowsASuccessStartingWith($"Comparison report saved to: {ResultsFolder.Path}")
            .ShowsNoError();
        Asserting.That(folder).HasAComparisonSummary();
        var success = new ExitStatus.Success();
        Asserting.That(exit).ExitedWith(success);
    }

    [Fact]
    public async Task UserGetsTheRunTheyJustMeasuredCompared_AfterATestRun()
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
        var testExit = Terminal.PerformanceTester.Exit.Read();
        var success = new ExitStatus.Success();
        Asserting.That(testExit).ExitedWith(success);

        // When
        var compare = new Command.Compare();
        var folderOption = new Option.Folder(ResultsFolder.Path);
        await Terminal.PerformanceTester.RunAsync(compare, folderOption);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = Terminal.PerformanceTester.Messages.Read();
        var folder = ResultsFolder.Read();
        var compareExit = Terminal.PerformanceTester.Exit.Read();
        Asserting.That(messages)
            .ShowsASuccessStartingWith($"Comparison report saved to: {ResultsFolder.Path}")
            .ShowsNoOtherWarning()
            .ShowsNoError();
        Asserting.That(folder).HasTheReportsOfOneTestRunAndTheirComparison();
        Asserting.That(compareExit).ExitedWith(success);
    }

    [Fact]
    public async Task UserComparesTestRuns_WithoutRabbitMqOrPostgres()
    {
        // Given
        ResultsFolder.HasTheReportsOfATestRun();
        var rabbitMqPort = new EnvironmentVariable.RabbitMqPort();
        Terminal.Export(rabbitMqPort, "1");
        var postgresPort = new EnvironmentVariable.PostgresPort();
        Terminal.Export(postgresPort, "1");

        // When
        var compare = new Command.Compare();
        var folderOption = new Option.Folder(ResultsFolder.Path);
        await Terminal.PerformanceTester.RunAsync(compare, folderOption);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = Terminal.PerformanceTester.Messages.Read();
        var folder = ResultsFolder.Read();
        var exit = Terminal.PerformanceTester.Exit.Read();
        Asserting.That(messages).ShowsNoError();
        Asserting.That(folder).HasAComparisonSummary();
        var success = new ExitStatus.Success();
        Asserting.That(exit).ExitedWith(success);
    }

    [Fact]
    public async Task UserIsWarnedThereIsNothingToCompare_AfterComparingAnEmptyFolder()
    {
        // Given
        ResultsFolder.IsEmpty();

        // When
        var compare = new Command.Compare();
        var folderOption = new Option.Folder(ResultsFolder.Path);
        await Terminal.PerformanceTester.RunAsync(compare, folderOption);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = Terminal.PerformanceTester.Messages.Read();
        var exit = Terminal.PerformanceTester.Exit.Read();
        Asserting.That(messages)
            .ShowsTheWarning($"No test report files found in: {ResultsFolder.Path}")
            .ShowsNoError();
        var rejected = new ExitStatus.Rejected();
        Asserting.That(exit).ExitedWith(rejected);
    }

    [Fact]
    public async Task UserIsToldTheFolderIsMissing_AfterComparingOneThatDoesNotExist()
    {
        // Given
        ResultsFolder.IsMissing();

        // When
        var compare = new Command.Compare();
        var folderOption = new Option.Folder(ResultsFolder.Path);
        await Terminal.PerformanceTester.RunAsync(compare, folderOption);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = Terminal.PerformanceTester.Messages.Read();
        var exit = Terminal.PerformanceTester.Exit.Read();
        Asserting.That(messages)
            .ShowsOnlyTheError($"Results folder not found: {ResultsFolder.Path}");
        var rejected = new ExitStatus.Rejected();
        Asserting.That(exit).ExitedWith(rejected);
    }
}
