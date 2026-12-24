namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

/// <summary>"=== Performance Test Configuration ===": each setting the test runs with.</summary>
public sealed class ConfigurationTable
{
    private readonly Func<CliRun> _run;

    internal ConfigurationTable(Func<CliRun> run) => _run = run;

    public Task<ConfigurationTableSnapshot> ReadAsync()
    {
        var lines = _run().Lines;
        var settings = OutputLines.ReadTable(lines, "Performance Test Configuration")
            .Select(row => Option.ReadConfigurationRow(row.Label, row.Value))
            .ToList();
        var snapshot = new ConfigurationTableSnapshot(settings);
        return Task.FromResult(snapshot);
    }
}
