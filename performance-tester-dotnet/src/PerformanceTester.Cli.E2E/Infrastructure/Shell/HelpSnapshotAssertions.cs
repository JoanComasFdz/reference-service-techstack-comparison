namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

public static class HelpSnapshotAssertions
{
    public static AssertingThat<HelpSnapshot> ListsTheCommands(
        this AssertingThat<HelpSnapshot> assertingThat,
        params Command[] expected)
    {
        var shown = assertingThat.InstanceToAssert.Commands;
        Assert.True(
            shown.SequenceEqual(expected),
            $"The help lists the commands {FormatNames(shown)}, but {FormatNames(expected)} were expected.");
        return assertingThat;
    }

    /// <summary>Each option is listed, with the value it carries as its default.</summary>
    public static AssertingThat<HelpSnapshot> ListsTheOptionsWithTheirDefaults(
        this AssertingThat<HelpSnapshot> assertingThat,
        params Option[] expected)
    {
        var shown = assertingThat.InstanceToAssert.Options;
        var missing = expected.Where(option => !shown.Contains(option)).ToList();
        Assert.True(
            missing.Count == 0,
            $"The help lists the options {FormatShown(shown)}, but {FormatShown(missing)} were expected too.");
        return assertingThat;
    }

    public static AssertingThat<HelpSnapshot> Describes(
        this AssertingThat<HelpSnapshot> assertingThat,
        string expected)
    {
        var shown = assertingThat.InstanceToAssert.Description;
        Assert.True(shown == expected, $"The help describes the tool as \"{shown}\", but \"{expected}\" was expected.");
        return assertingThat;
    }

    private static string FormatNames(IEnumerable<Command> commands)
    {
        var names = commands.Select(command => $"\"{command.ToShownText()}\"");
        return string.Join(", ", names);
    }

    private static string FormatShown(IEnumerable<Option> options)
    {
        var shown = options.Select(option => option.ToShownValue().Match(
            some => $"\"{option.ToName()} [default: {some.Value}]\"",
            none => $"\"{option.ToName()}\""));
        return string.Join(", ", shown);
    }
}
