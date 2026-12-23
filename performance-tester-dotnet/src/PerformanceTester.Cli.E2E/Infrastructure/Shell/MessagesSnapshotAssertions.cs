namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

public static class MessagesSnapshotAssertions
{
    public static AssertingThat<MessagesSnapshot> ShowsTheSuccess(
        this AssertingThat<MessagesSnapshot> assertingThat,
        string expected) =>
        Shows(assertingThat, "[OK]", assertingThat.InstanceToAssert.Successes, expected);

    public static AssertingThat<MessagesSnapshot> ShowsTheWarning(
        this AssertingThat<MessagesSnapshot> assertingThat,
        string expected) =>
        Shows(assertingThat, "[WARN]", assertingThat.InstanceToAssert.Warnings, expected);

    public static AssertingThat<MessagesSnapshot> ShowsTheError(
        this AssertingThat<MessagesSnapshot> assertingThat,
        string expected) =>
        Shows(assertingThat, "[ERROR]", assertingThat.InstanceToAssert.Errors, expected);

    /// <summary>An [OK] line that starts with <paramref name="expected"/>: the rest is the CLI's detail.</summary>
    public static AssertingThat<MessagesSnapshot> ShowsASuccessStartingWith(
        this AssertingThat<MessagesSnapshot> assertingThat,
        string expected) =>
        ShowsOneStartingWith(assertingThat, "[OK]", assertingThat.InstanceToAssert.Successes, expected);

    /// <summary>An [ERROR] line that starts with <paramref name="expected"/>: the rest is the CLI's detail.</summary>
    public static AssertingThat<MessagesSnapshot> ShowsAnErrorStartingWith(
        this AssertingThat<MessagesSnapshot> assertingThat,
        string expected) =>
        ShowsOneStartingWith(assertingThat, "[ERROR]", assertingThat.InstanceToAssert.Errors, expected);

    /// <summary>Nothing but the CLI's own message: no log error, no exception.</summary>
    public static AssertingThat<MessagesSnapshot> ShowsNoLoggedError(this AssertingThat<MessagesSnapshot> assertingThat)
    {
        var logged = assertingThat.InstanceToAssert.LoggedErrors;
        Assert.True(
            logged.Count == 0,
            $"The terminal shows the logged errors {Quoted(logged)}, but none was expected.");
        return assertingThat;
    }

    private static AssertingThat<MessagesSnapshot> Shows(
        AssertingThat<MessagesSnapshot> assertingThat,
        string tag,
        IReadOnlyList<string> shown,
        string expected)
    {
        Assert.True(
            shown.Contains(expected),
            $"The terminal shows the {tag} lines {Quoted(shown)}, but \"{expected}\" was expected.");
        return assertingThat;
    }

    private static AssertingThat<MessagesSnapshot> ShowsOneStartingWith(
        AssertingThat<MessagesSnapshot> assertingThat,
        string tag,
        IReadOnlyList<string> shown,
        string expected)
    {
        Assert.True(
            shown.Any(line => line.StartsWith(expected, StringComparison.Ordinal)),
            $"The terminal shows the {tag} lines {Quoted(shown)}, but one starting with \"{expected}\" was expected.");
        return assertingThat;
    }

    private static string Quoted(IReadOnlyList<string> lines)
    {
        if (lines.Count == 0)
        {
            return "(none)";
        }

        var quoted = lines.Select(line => $"\"{line}\"");
        return string.Join(", ", quoted);
    }
}
