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
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var folder = await ResultsFolder.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages)
            .ShowsASuccessStartingWith($"Comparison report saved to: {ResultsFolder.Path}")
            .ShowsNoLoggedError();
        Asserting.That(folder).HasAComparisonSummary();
        var success = new ExitStatus.Success();
        Asserting.That(exit).ExitedWith(success);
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
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var folder = await ResultsFolder.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages).ShowsNoLoggedError();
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
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages)
            .ShowsTheWarning($"No test report files found in: {ResultsFolder.Path}")
            .ShowsNoLoggedError();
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
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages)
            .ShowsTheError($"Results folder not found: {ResultsFolder.Path}")
            .ShowsNoLoggedError();
        var rejected = new ExitStatus.Rejected();
        Asserting.That(exit).ExitedWith(rejected);
    }
}
