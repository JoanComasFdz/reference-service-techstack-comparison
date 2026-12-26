using System.Text.RegularExpressions;

namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

/// <summary>What <c>--help</c> prints: a description, the commands, and the options with their defaults.</summary>
public sealed partial class Help
{
    private readonly PerformanceTesterCli _cli;

    internal Help(PerformanceTesterCli cli) => _cli = cli;

    public HelpSnapshot Read()
    {
        var lines = _cli.ReadFinishedRun().Lines;
        var description = OutputLines.ReadSection(lines, "Description:")
            .Select(line => line.Trim())
            .DefaultIfEmpty(string.Empty)
            .First();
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
            .Select(ReadOption)
            .ToList();

        var snapshot = new HelpSnapshot(description, commands, options);
        return snapshot;
    }

    private static Option ReadOption(Match match)
    {
        var name = match.Groups["name"].Value;
        var shownDefault = ReadDefault(match);
        return Option.Read(name, shownDefault);
    }

    // The [default: …] the line shows; none for a flag or an option without a default.
    private static PerformanceTester.Functional.Option<string> ReadDefault(Match match)
    {
        var shown = match.Groups["default"];
        return shown.Success
            ? new PerformanceTester.Functional.Option<string>.Some(shown.Value)
            : new PerformanceTester.Functional.Option<string>.None();
    }

    // "  -e, --events <events>   Number of events … [default: 10000]"
    [GeneratedRegex(@"^\s+(?:-\S+,\s+)*(?<name>--[\w-]+)(?:\s+<[^>]+>)?\s{2,}.*?(?:\[default:\s(?<default>[^\]]*)\])?\s*$")]
    private static partial Regex OptionLine();
}
