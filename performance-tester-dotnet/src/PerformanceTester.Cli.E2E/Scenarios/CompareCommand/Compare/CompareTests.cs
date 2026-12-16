namespace PerformanceTester.Cli.E2E.Scenarios.CompareCommand;

/// <summary>compare: one summary of every test run in a results folder.</summary>
public sealed class CompareTests(ITestOutputHelper output) : BaseE2E(output)
{
    [Fact]
    public async Task ComparingTestRunsWritesAComparisonSummary()
    {
        // Given
        ResultsFolder.HasTheReportsOfATestRun();

        // When
        await Terminal.PerformanceTester.RunAsync(new Command.Compare(), new Option.Folder(ResultsFolder.Path));
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var folder = await ResultsFolder.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages)
            .ShowsASuccessStartingWith($"Comparison report saved to: {ResultsFolder.Path}")
            .ShowsNoLoggedError();
        Asserting.That(folder).HasAComparisonSummary();
        Asserting.That(exit).ExitedWith(new ExitStatus.Success());
    }

    [Fact]
    public async Task ComparingNeedsNeitherRabbitMqNorPostgres()
    {
        // Given
        ResultsFolder.HasTheReportsOfATestRun();
        Terminal.Export(new EnvironmentVariable.RabbitMqPort(), "1");
        Terminal.Export(new EnvironmentVariable.PostgresPort(), "1");

        // When
        await Terminal.PerformanceTester.RunAsync(new Command.Compare(), new Option.Folder(ResultsFolder.Path));
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var folder = await ResultsFolder.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages).ShowsNoLoggedError();
        Asserting.That(folder).HasAComparisonSummary();
        Asserting.That(exit).ExitedWith(new ExitStatus.Success());
    }

    [Fact]
    public async Task ComparingAnEmptyFolderWarnsThatThereIsNothingToCompare()
    {
        // Given
        ResultsFolder.IsEmpty();

        // When
        await Terminal.PerformanceTester.RunAsync(new Command.Compare(), new Option.Folder(ResultsFolder.Path));
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages)
            .ShowsTheWarning($"No test report files found in: {ResultsFolder.Path}")
            .ShowsNoLoggedError();
        Asserting.That(exit).ExitedWith(new ExitStatus.Rejected());
    }

    [Fact]
    public async Task ComparingAMissingFolderIsRejected()
    {
        // Given
        ResultsFolder.IsMissing();

        // When
        await Terminal.PerformanceTester.RunAsync(new Command.Compare(), new Option.Folder(ResultsFolder.Path));
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages)
            .ShowsTheError($"Results folder not found: {ResultsFolder.Path}")
            .ShowsNoLoggedError();
        Asserting.That(exit).ExitedWith(new ExitStatus.Rejected());
    }
}
