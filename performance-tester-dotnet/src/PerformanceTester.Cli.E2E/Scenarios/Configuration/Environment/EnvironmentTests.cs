namespace PerformanceTester.Cli.E2E.Scenarios.Configuration;

/// <summary>The PERFTEST_ environment variables: where the CLI finds RabbitMQ and PostgreSQL.</summary>
public sealed class EnvironmentTests(ITestOutputHelper output) : BaseE2E(output)
{
    [Fact]
    public async Task AnInvalidEnvironmentVariableIsRejectedWithItsReason()
    {
        // Given
        Terminal.Export(new EnvironmentVariable.PostgresPort(), "abc");

        // When
        await Terminal.PerformanceTester.RunAsync(
            new Command.Test(),
            new Option.Port(ReferenceService.Port),
            new Option.Database(ReferenceService.Database));
        await Terminal.PerformanceTester.WaitUntilFinishedAsync();

        // Then
        var messages = await Terminal.PerformanceTester.Messages.ReadAsync();
        var exit = await Terminal.PerformanceTester.Exit.ReadAsync();
        Asserting.That(messages)
            .ShowsTheError("Configuration error: Port must be a number (got: 'abc')")
            .ShowsNoLoggedError();
        Asserting.That(exit).ExitedWith(new ExitStatus.Rejected());
    }
}
