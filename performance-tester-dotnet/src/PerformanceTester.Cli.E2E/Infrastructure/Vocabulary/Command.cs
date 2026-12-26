using Dunet;

namespace PerformanceTester.Cli.E2E.Infrastructure.Vocabulary;

/// <summary>A command of the performance-tester CLI, as the user types it and as its help lists it.</summary>
[Union]
public partial record Command
{
    public partial record Test;

    public partial record Compare;

    /// <summary>What the CLI shows (or the user types) that no case names yet.</summary>
    public partial record Unlisted(string Shown);

    /// <summary>The only place the commands' names live.</summary>
    public string ToShownText() => Match(
        test => "test",
        compare => "compare",
        unlisted => unlisted.Shown);

    private static readonly Command[] s_known = [new Test(), new Compare()];

    /// <summary>The command the CLI shows as <paramref name="shown"/>; derived from <see cref="ToShownText"/>.</summary>
    public static Command Read(string shown)
    {
        var unlisted = new Unlisted(shown);
        return s_known
            .Where(command => command.ToShownText() == shown)
            .DefaultIfEmpty(unlisted)
            .First();
    }
}
