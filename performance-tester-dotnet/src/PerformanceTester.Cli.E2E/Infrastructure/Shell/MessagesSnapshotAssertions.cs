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

    /// <summary>A [WARN] line that starts with <paramref name="expected"/>: the rest is the CLI's detail.</summary>
    public static AssertingThat<MessagesSnapshot> ShowsAWarningStartingWith(
        this AssertingThat<MessagesSnapshot> assertingThat,
        string expected) =>
        ShowsOneStartingWith(assertingThat, "[WARN]", assertingThat.InstanceToAssert.Warnings, expected);

    /// <summary>The one [ERROR] line <paramref name="expected"/>, and no other.</summary>
    public static AssertingThat<MessagesSnapshot> ShowsOnlyTheError(
        this AssertingThat<MessagesSnapshot> assertingThat,
        string expected) =>
        ShowsOnlyTheErrors(assertingThat, expected);

    /// <summary>Every [ERROR] line in <paramref name="expected"/>, in any order, and no other.</summary>
    public static AssertingThat<MessagesSnapshot> ShowsOnlyTheErrors(
        this AssertingThat<MessagesSnapshot> assertingThat,
        params string[] expected)
    {
        var shown = assertingThat.InstanceToAssert.Errors;
        var shownSorted = shown.Order(StringComparer.Ordinal);
        var expectedSorted = expected.Order(StringComparer.Ordinal);
        var expectedText = Quote(expected);
        Assert.True(
            shownSorted.SequenceEqual(expectedSorted),
            $"The terminal shows the [ERROR] lines {Quote(shown)}, but only {expectedText} was expected.");
        return assertingThat;
    }

    /// <summary>One [ERROR] line, which starts with <paramref name="expected"/> (the rest is the CLI's detail), and no other.</summary>
    public static AssertingThat<MessagesSnapshot> ShowsOnlyAnErrorStartingWith(
        this AssertingThat<MessagesSnapshot> assertingThat,
        string expected)
    {
        var shown = assertingThat.InstanceToAssert.Errors;
        Assert.True(
            shown.Count == 1 && shown[0].StartsWith(expected, StringComparison.Ordinal),
            $"The terminal shows the [ERROR] lines {Quote(shown)}, but only one starting with \"{expected}\" was expected.");
        return assertingThat;
    }

    /// <summary>
    /// No [WARN] line but <paramref name="expected"/>, and the coarse CPU time ones: those depend on how much CPU the
    /// machine running the scenario gives the service, not on what the scenario does, so any of them may show.
    /// </summary>
    public static AssertingThat<MessagesSnapshot> ShowsNoOtherWarning(
        this AssertingThat<MessagesSnapshot> assertingThat,
        params string[] expected)
    {
        var shown = assertingThat.InstanceToAssert.Warnings;
        var unexpected = shown
            .Where(line => !expected.Contains(line) && !IsCoarseCpuTime(line))
            .ToList();
        Assert.True(
            unexpected.Count == 0,
            $"The terminal shows the [WARN] lines {Quote(unexpected)}, but none other than {Quote(expected)} was expected.");
        return assertingThat;
    }

    public static AssertingThat<MessagesSnapshot> ShowsNoError(this AssertingThat<MessagesSnapshot> assertingThat)
    {
        var shown = assertingThat.InstanceToAssert.Errors;
        Assert.True(
            shown.Count == 0,
            $"The terminal shows the [ERROR] lines {Quote(shown)}, but none was expected.");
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
            $"The terminal shows the {tag} lines {Quote(shown)}, but \"{expected}\" was expected.");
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
            $"The terminal shows the {tag} lines {Quote(shown)}, but one starting with \"{expected}\" was expected.");
        return assertingThat;
    }

    // "Event test: the service's CPU time is only 2 steps of the 10 ms CPU clock, so …"
    private static bool IsCoarseCpuTime(string line) =>
        line.Contains(": the service's CPU time is only ", StringComparison.Ordinal);

    private static string Quote(IReadOnlyList<string> lines)
    {
        if (lines.Count == 0)
        {
            return "(none)";
        }

        var quoted = lines.Select(line => $"\"{line}\"");
        return string.Join(", ", quoted);
    }
}
