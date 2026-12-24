namespace PerformanceTester.Cli.E2E.Infrastructure.Disk;

public static class ContainerMetricsSnapshotAssertions
{
    /// <summary>Each container has a report naming it, with its Docker id and at least one sample.</summary>
    public static AssertingThat<ContainerMetricsSnapshot> MonitoredTheContainers(
        this AssertingThat<ContainerMetricsSnapshot> assertingThat,
        params Container[] expected)
    {
        var monitored = assertingThat.InstanceToAssert.Containers;
        foreach (var container in expected)
        {
            var report = monitored.FirstOrDefault(m => m.Container == container);
            Assert.True(
                report is { Samples: > 0 } && IsDockerId(report.Id),
                $"The reports name {FormatList(monitored)}, but \"{container.ToShownText()}\" with its " +
                "container id and its samples was expected.");
        }

        return assertingThat;
    }

    // A Docker id is 64 hex digits (the CLI may shorten it to the 12 `docker ps` shows).
    private static bool IsDockerId(string id)
    {
        return id.Length is 12 or 64 && id.All(Uri.IsHexDigit);
    }

    private static string FormatList(IReadOnlyList<MonitoredContainer> monitored)
    {
        if (monitored.Count == 0)
        {
            return "no container";
        }

        var shown = monitored.Select(m => $"\"{m.Container.ToShownText()}\" (id \"{m.Id}\", {m.Samples} samples)");
        return string.Join(", ", shown);
    }
}
