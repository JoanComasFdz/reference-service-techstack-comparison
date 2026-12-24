namespace PerformanceTester.Cli.E2E.Scenarios.Configuration;

/// <summary>The PERFTEST_ environment variables: where the CLI finds RabbitMQ and PostgreSQL.</summary>
public sealed class EnvironmentTests(ITestOutputHelper output) : BaseE2E(output)
{
    [Fact]
    public async Task UserSeesWhyTheEnvironmentIsWrong_AfterSettingAnInvalidVariable()
    {
        // Given
        var postgresPort = new EnvironmentVariable.PostgresPort();
        Terminal.Export(postgresPort, "abc");

        // When
        var test = new Command.Test();
        var port = new Option.Port(ReferenceService.Port);
        var database = new Option.Database(ReferenceService.Database);
        await Terminal.PerformanceTester.RunAsync(test, port, database);
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages)
            .ShowsTheError("Configuration error: Port must be a number (got: 'abc')")
            .ShowsNoLoggedError();
        var rejected = new ExitStatus.Rejected();
        Asserting.That(exit).ExitedWith(rejected);
    }
}
