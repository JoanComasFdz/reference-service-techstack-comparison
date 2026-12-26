namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

/// <summary>"=== Performance Test Configuration ===": each setting the test runs with.</summary>
public sealed class ConfigurationTable
{
    private readonly PerformanceTesterCli _cli;

    internal ConfigurationTable(PerformanceTesterCli cli) => _cli = cli;

    public ConfigurationTableSnapshot Read()
    {
        var lines = _cli.ReadFinishedRun().Lines;
        var settings = OutputLines.ReadTable(lines, "Performance Test Configuration")
            .Select(row => Option.ReadConfigurationRow(row.Label, row.Value))
            .ToList();
        var snapshot = new ConfigurationTableSnapshot(settings);
        return snapshot;
    }
}
