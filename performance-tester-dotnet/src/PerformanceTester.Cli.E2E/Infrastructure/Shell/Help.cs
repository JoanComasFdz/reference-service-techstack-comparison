using System.Text.RegularExpressions;

namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

/// <summary>What <c>--help</c> prints: a description, the commands, and the options with their defaults.</summary>
public sealed partial class Help
{
    private readonly Func<CliRun> _run;

    internal Help(Func<CliRun> run) => _run = run;

    public Task<HelpSnapshot> ReadAsync()
    {
        var lines = _run().Lines;
        var description = OutputLines.ReadSection(lines, "Description:").FirstOrDefault()?.Trim() ?? string.Empty;
        var commands = OutputLines.ReadSection(lines, "Commands:")
            .Select(line =>
            {
                var name = line.Trim().Split(' ')[0];
                return Command.Read(name);
            })
            .ToList();
        var options = OutputLines.ReadSection(lines, "Options:")
            .Select(line => OptionLine().Match(line))
            .Where(match => match.Success)
            .Select(match => Option.Read(
                match.Groups["name"].Value,
                match.Groups["default"].Success ? match.Groups["default"].Value : null))
            .ToList();

        var snapshot = new HelpSnapshot(description, commands, options);
        return Task.FromResult(snapshot);
    }

    // "  -e, --events <events>   Number of events … [default: 10000]"
    [GeneratedRegex(@"^\s+(?:-\S+,\s+)*(?<name>--[\w-]+)(?:\s+<[^>]+>)?\s{2,}.*?(?:\[default:\s(?<default>[^\]]*)\])?\s*$")]
    private static partial Regex OptionLine();
}
