namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

public sealed record MessagesSnapshot(
    IReadOnlyList<string> Successes,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> LoggedErrors);
