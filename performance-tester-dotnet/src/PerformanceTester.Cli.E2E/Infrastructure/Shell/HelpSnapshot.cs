namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

/// <summary>The help as shown. An option with a default is read with it; a flag or an option without one, without.</summary>
public sealed record HelpSnapshot(string Description, IReadOnlyList<Command> Commands, IReadOnlyList<Option> Options);
