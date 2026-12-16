using System.Text.RegularExpressions;

namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

/// <summary>
/// What the CLI tells the user: its [OK], [WARN] and [ERROR] lines, and the errors its log writes to the terminal
/// (log lines at ERR or FTL, and an unhandled exception).
/// </summary>
public sealed partial class Messages
{
    private readonly Func<CliRun> _run;

    internal Messages(Func<CliRun> run) => _run = run;

    public Task<MessagesSnapshot> ReadAsync()
    {
        var lines = _run().Lines;
        return Task.FromResult(new MessagesSnapshot(
            Successes: Tagged(lines, "[OK] "),
            Warnings: Tagged(lines, "[WARN] "),
            Errors: Tagged(lines, "[ERROR] "),
            LoggedErrors: lines
                .Where(line => LoggedError().IsMatch(line)
                               || line.StartsWith("Unhandled exception", StringComparison.Ordinal))
                .ToList()));
    }

    private static List<string> Tagged(IReadOnlyList<string> lines, string tag) =>
        lines.Where(line => line.StartsWith(tag, StringComparison.Ordinal))
            .Select(line => line[tag.Length..])
            .ToList();

    // "[12:59:54 ERR] ❌ Failed to connect to RabbitMQ"
    [GeneratedRegex(@"^\[\d{2}:\d{2}:\d{2}Z? (ERR|FTL)\]")]
    private static partial Regex LoggedError();
}

public sealed record MessagesSnapshot(
    IReadOnlyList<string> Successes,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> LoggedErrors);
