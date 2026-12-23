namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

public static class ExitSnapshotAssertions
{
    public static AssertingThat<ExitSnapshot> ExitedWith(
        this AssertingThat<ExitSnapshot> assertingThat,
        ExitStatus expected)
    {
        var shown = assertingThat.InstanceToAssert.Status;
        Assert.True(
            shown == expected,
            $"The CLI exited with {shown.ToShownText()}, but {expected.ToShownText()} was expected.");
        return assertingThat;
    }
}
