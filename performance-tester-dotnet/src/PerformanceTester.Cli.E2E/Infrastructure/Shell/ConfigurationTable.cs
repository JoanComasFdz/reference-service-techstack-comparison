namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

/// <summary>"=== Performance Test Configuration ===": each setting the test runs with.</summary>
public sealed class ConfigurationTable
{
    private readonly Func<CliRun> _run;

    internal ConfigurationTable(Func<CliRun> run) => _run = run;

    public Task<ConfigurationTableSnapshot> ReadAsync()
    {
        var settings = OutputLines.Table(_run().Lines, "Performance Test Configuration")
            .Select(row => Option.ReadConfigurationRow(row.Label, row.Value))
            .ToList();
        return Task.FromResult(new ConfigurationTableSnapshot(settings));
    }
}

/// <summary>The settings as shown, each read as the option it shows.</summary>
public sealed record ConfigurationTableSnapshot(IReadOnlyList<Option> Settings);
