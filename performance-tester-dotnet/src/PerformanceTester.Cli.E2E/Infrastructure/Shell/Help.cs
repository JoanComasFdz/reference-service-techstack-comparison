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
        var description = OutputLines.Section(lines, "Description:").FirstOrDefault()?.Trim() ?? string.Empty;
        var commands = OutputLines.Section(lines, "Commands:")
            .Select(line => Command.Read(line.Trim().Split(' ')[0]))
            .ToList();
        var options = OutputLines.Section(lines, "Options:")
            .Select(line => OptionLine().Match(line))
            .Where(match => match.Success)
            .Select(match => Option.Read(
                match.Groups["name"].Value,
                match.Groups["default"].Success ? match.Groups["default"].Value : null))
            .ToList();

        return Task.FromResult(new HelpSnapshot(description, commands, options));
    }

    // "  -e, --events <events>   Number of events … [default: 10000]"
    [GeneratedRegex(@"^\s+(?:-\S+,\s+)*(?<name>--[\w-]+)(?:\s+<[^>]+>)?\s{2,}.*?(?:\[default:\s(?<default>[^\]]*)\])?\s*$")]
    private static partial Regex OptionLine();
}

/// <summary>The help as shown. An option with a default is read with it; a flag or an option without one, without.</summary>
public sealed record HelpSnapshot(string Description, IReadOnlyList<Command> Commands, IReadOnlyList<Option> Options);
