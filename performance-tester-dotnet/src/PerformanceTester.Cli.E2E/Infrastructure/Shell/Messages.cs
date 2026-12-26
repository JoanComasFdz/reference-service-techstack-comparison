using System.Text.RegularExpressions;

namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

/// <summary>
/// What the CLI tells the user: its [OK], [WARN] and [ERROR] lines, and the errors its log writes to the terminal
/// (log lines at ERR or FTL, and an unhandled exception).
/// </summary>
public sealed partial class Messages
{
    private readonly PerformanceTesterCli _cli;

    internal Messages(PerformanceTesterCli cli) => _cli = cli;

    public MessagesSnapshot Read()
    {
        var lines = _cli.ReadFinishedRun().Lines;
        var successes = SelectTagged(lines, "[OK] ");
        var warnings = SelectTagged(lines, "[WARN] ");
        var errors = SelectTagged(lines, "[ERROR] ");
        var loggedErrors = lines
            .Where(line => LoggedError().IsMatch(line)
                           || line.StartsWith("Unhandled exception", StringComparison.Ordinal))
            .ToList();
        var snapshot = new MessagesSnapshot(
            Successes: successes,
            Warnings: warnings,
            Errors: errors,
            LoggedErrors: loggedErrors);
        return snapshot;
    }

    private static List<string> SelectTagged(IReadOnlyList<string> lines, string tag) =>
        lines.Where(line => line.StartsWith(tag, StringComparison.Ordinal))
            .Select(line => line[tag.Length..])
            .ToList();

    // "[12:59:54 ERR] ❌ Failed to connect to RabbitMQ"
    [GeneratedRegex(@"^\[\d{2}:\d{2}:\d{2}Z? (ERR|FTL)\]")]
    private static partial Regex LoggedError();
}
