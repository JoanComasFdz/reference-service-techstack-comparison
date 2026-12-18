namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

/// <summary>The settings as shown, each read as the option it shows.</summary>
public sealed record ConfigurationTableSnapshot(IReadOnlyList<Option> Settings);
