using PerformanceTester.Functional;

namespace PerformanceTester.Cli.E2E.Infrastructure.Shell;

public static class ConfigurationTableSnapshotAssertions
{
    public static AssertingThat<ConfigurationTableSnapshot> ShowsTheSettings(
        this AssertingThat<ConfigurationTableSnapshot> assertingThat,
        params Option[] expected)
    {
        var shown = assertingThat.InstanceToAssert.Settings;
        foreach (var setting in expected)
        {
            var name = setting.ToName();
            var row = setting.ToConfigurationLabel().ValueOr(name);
            var inRow = shown.Where(option => option.ToName() == name).ToList();
            var shownValue = inRow
                .Select(option => option.ToShownValue().ValueOr(string.Empty))
                .DefaultIfEmpty("(no row)")
                .First();
            var expectedValue = setting.ToShownValue().ValueOr(string.Empty);
            Assert.True(
                inRow.Contains(setting),
                $"The configuration table shows {row} \"{shownValue}\", but \"{expectedValue}\" was expected.");
        }

        return assertingThat;
    }

    /// <summary>No configuration table: the CLI rejected the command before it started a test.</summary>
    public static AssertingThat<ConfigurationTableSnapshot> IsNotShown(
        this AssertingThat<ConfigurationTableSnapshot> assertingThat)
    {
        var shown = assertingThat.InstanceToAssert.Settings;
        Assert.True(
            shown.Count == 0,
            $"The terminal shows a configuration table with {shown.Count} settings, but none was expected.");
        return assertingThat;
    }
}
