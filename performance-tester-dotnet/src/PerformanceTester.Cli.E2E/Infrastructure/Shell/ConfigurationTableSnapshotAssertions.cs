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
            var row = setting.ToConfigurationLabel();
            var shownInRow = shown.FirstOrDefault(option => option.ToName() == setting.ToName());
            Assert.True(
                shownInRow == setting,
                $"The configuration table shows {row} \"{shownInRow?.ToShownValue() ?? "(no row)"}\", " +
                $"but \"{setting.ToShownValue()}\" was expected.");
        }

        return assertingThat;
    }
}
