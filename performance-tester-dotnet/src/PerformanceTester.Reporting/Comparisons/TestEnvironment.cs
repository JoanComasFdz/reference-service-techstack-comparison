using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// The comparison's "Test Environment" section: the machine, the runtime the comparison ran on, and when the runs
/// started and ended.
/// </summary>
internal static class TestEnvironment
{
    /// <summary>
    /// The section's lines. The machine is the first report's: every run is expected to be on the same one.
    /// </summary>
    /// <param name="reports">The runs compared.</param>
    /// <param name="runtimeVersion">The .NET version the comparison runs on.</param>
    public static IReadOnlyList<string> Lines(ReportsToCompare reports, System.Version runtimeVersion)
    {
        var system = reports.Value[0].System;
        var cores = Formatting.Count(system.Cpu.LogicalProcessors);
        var memory = Memory(system.Ram);
        var manufacturer = Manufacturer(system.Ram);
        var platform = $"- **Platform:** {system.Os} {system.OsRelease}".Trim();
        var storage = Storage(system);
        var run = TestRun(reports.Value);
        return
        [
            "## Test Environment",
            string.Empty,
            "**Hardware & System:**",
            $"- **CPU Model:** {system.Cpu.Model}",
            $"- **CPU Cores:** {cores} cores",
            $"- **Total Memory:** {memory}",
            .. manufacturer,
            platform,
            $"- **.NET Version:** {runtimeVersion}",
            string.Empty,
            .. storage,
            .. run,
        ];
    }

    /// <summary>The size, then the type and speed when they are known: "31.25 GB DDR5 @ 5200 MHz".</summary>
    private static string Memory(RamInfo ram)
    {
        var size = ram.TotalGb.ToString("F2", CultureInfo.InvariantCulture);
        var type = string.IsNullOrEmpty(ram.Type) ? string.Empty : $" {ram.Type}";
        var speed = string.IsNullOrEmpty(ram.Speed) ? string.Empty : $" @ {ram.Speed}";
        return $"{size} GB{type}{speed}";
    }

    private static IReadOnlyList<string> Manufacturer(RamInfo ram) =>
        string.IsNullOrEmpty(ram.Manufacturer) ? [] : [$"- **Memory Manufacturer:** {ram.Manufacturer}"];

    /// <summary>
    /// Each drive with its type, model (when known) and capacity. Under WSL the drives are the Windows host's.
    /// </summary>
    private static IReadOnlyList<string> Storage(SystemInfo system)
    {
        if (system.Disks.Count == 0)
        {
            return ["**Storage:** Unable to retrieve disk information", string.Empty];
        }

        var count = Formatting.Count(system.Disks.Count);
        var drives = string.IsNullOrEmpty(system.WslVersion)
            ? $"{count} drive(s)"
            : $"{count} physical drive(s) on Windows host";
        var disks = system.Disks.SelectMany((disk, index) => Disk(disk, index + 1));
        return [$"**Storage ({drives}):**", string.Empty, .. disks];
    }

    private static IReadOnlyList<string> Disk(DiskInfo disk, int number)
    {
        var drive = Formatting.Count(number);
        IReadOnlyList<string> model = string.IsNullOrEmpty(disk.Model) ? [] : [$"- **Model:** {disk.Model}"];
        return
        [
            $"**Drive {drive}:** {disk.Name}",
            $"- **Type:** {disk.Type}",
            .. model,
            $"- **Capacity:** {disk.Size}",
            string.Empty,
        ];
    }

    /// <summary>
    /// When the first run started and the last one ended (its start plus its runtime), the time between them, and how
    /// many runs there are.
    /// </summary>
    private static IReadOnlyList<string> TestRun(IReadOnlyList<TestReport> reports)
    {
        var start = reports.Min(report => report.TestDate);
        var end = reports.Max(Ended);
        var duration = Formatting.Duration((end - start).TotalSeconds);
        var startText = Formatting.UtcDate(start);
        var endText = Formatting.UtcDate(end);
        var services = Formatting.Count(reports.Count);
        return
        [
            "**Test Run Information:**",
            $"- **Start Time:** {startText}",
            $"- **End Time:** {endText}",
            $"- **Total Duration:** {duration}",
            $"- **Number of Services Tested:** {services}",
            string.Empty,
        ];
    }

    private static DateTime Ended(TestReport report) => report.TestDate.AddSeconds(report.TotalRuntimeSeconds);
}
