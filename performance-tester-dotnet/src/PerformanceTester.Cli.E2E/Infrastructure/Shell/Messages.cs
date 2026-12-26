namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

/// <summary>What the CLI tells the user: its [OK], [WARN] and [ERROR] lines.</summary>
public sealed class Messages
{
    private readonly PerformanceTesterCli _cli;

    internal Messages(PerformanceTesterCli cli) => _cli = cli;

    public MessagesSnapshot Read()
    {
        var lines = _cli.ReadFinishedRun().Lines;
        var successes = SelectTagged(lines, "[OK] ");
        var warnings = SelectTagged(lines, "[WARN] ");
        var errors = SelectTagged(lines, "[ERROR] ");
        var snapshot = new MessagesSnapshot(
            Successes: successes,
            Warnings: warnings,
            Errors: errors);
        return snapshot;
    }

    private static List<string> SelectTagged(IReadOnlyList<string> lines, string tag) =>
        lines.Where(line => line.StartsWith(tag, StringComparison.Ordinal))
            .Select(line => line[tag.Length..])
            .ToList();
}
