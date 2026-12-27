using PerformanceTester.Reporting.ValueObjects;

namespace PerformanceTester.Reporting.Comparisons;

/// <summary>
/// The comparison's "Test Environment" section: the machine, the runtime the comparison ran on, and when the runs
/// started and ended.
/// </summary>
internal static class TestEnvironment
{
    /// <summary>
    /// The section's lines. The machine and the tester are <paramref name="reference"/>'s, a run of the reference group
    /// (<see cref="Comparability"/>): a run on another machine or by another tester is named in a warning.
    /// </summary>
    /// <param name="reports">The runs compared.</param>
    /// <param name="reference">A run of the reference group.</param>
    /// <param name="runtimeVersion">The .NET version the comparison runs on.</param>
    public static IReadOnlyList<string> Render(ReportsToCompare reports, TestReport reference, System.Version runtimeVersion)
    {
        var system = reference.System;
        var tester = Comparability.ReadTesterCommit(reference.TesterVersion);
        var cores = Formatting.FormatCount(system.Cpu.LogicalProcessors);
        var memory = DescribeMemory(system);
        var manufacturer = DescribeManufacturer(system.Ram);
        var platform = $"- **Platform:** {system.Os} {system.OsRelease}".Trim();
        var storage = DescribeStorage(system);
        var run = DescribeTestRun(reports.Value);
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
            $"- **Tester Commit:** {tester}",
            string.Empty,
            .. storage,
            .. run,
        ];
    }

    /// <summary>
    /// The size, then the type and speed when they are known: "31.25 GB DDR5 @ 5200 MHz"; "(WSL's share, not the
    /// Windows host's)" after it when WSL2 couldn't ask the host; "Unknown" when it couldn't be read.
    /// </summary>
    private static string DescribeMemory(SystemInfo system)
    {
        if (system.Ram is not { } ram)
        {
            return "Unknown";
        }

        var size = ram.TotalGb.ToString("F2", CultureInfo.InvariantCulture);
        var type = string.IsNullOrEmpty(ram.Type) ? string.Empty : $" {ram.Type}";
        var speed = string.IsNullOrEmpty(ram.Speed) ? string.Empty : $" @ {ram.Speed}";
        var source = IsWsl2Share(system, system.RamSource) ? " (WSL's share, not the Windows host's)" : string.Empty;
        return $"{size} GB{type}{speed}{source}";
    }

    private static IReadOnlyList<string> DescribeManufacturer(RamInfo? ram)
    {
        return string.IsNullOrEmpty(ram?.Manufacturer) ? [] : [$"- **Memory Manufacturer:** {ram.Manufacturer}"];
    }

    /// <summary>
    /// Whether a part was read inside WSL2 because the Windows host couldn't be asked. A report that doesn't say where
    /// (written before December 2026) read it from the host under WSL2.
    /// </summary>
    private static bool IsWsl2Share(SystemInfo system, HardwareSource? source)
    {
        return system.WslVersion == "WSL2" && source == HardwareSource.Wsl;
    }

    /// <summary>
    /// Each drive with its type, model (when known) and capacity. Under WSL2 the drives are the Windows host's, unless
    /// it couldn't be asked; then they are WSL's virtual disks. A report that doesn't say where (written before December
    /// 2026) is read as the host's under any WSL, as it was shown then.
    /// </summary>
    private static IReadOnlyList<string> DescribeStorage(SystemInfo system)
    {
        if (system.Disks.Count == 0)
        {
            return ["**Storage:** Unable to retrieve disk information", string.Empty];
        }

        var count = Formatting.FormatCount(system.Disks.Count);
        var source = system.DisksSource ?? (string.IsNullOrEmpty(system.WslVersion) ? HardwareSource.ThisMachine : HardwareSource.WindowsHost);
        var drives = source switch
        {
            HardwareSource.WindowsHost => $"{count} physical drive(s) on Windows host",
            HardwareSource.Wsl => $"{count} drive(s) seen by WSL, not the Windows host's",
            _ => $"{count} drive(s)",
        };
        var disks = system.Disks.SelectMany((disk, index) => DescribeDisk(disk, index + 1));
        return [$"**Storage ({drives}):**", string.Empty, .. disks];
    }

    private static IReadOnlyList<string> DescribeDisk(DiskInfo disk, int number)
    {
        var drive = Formatting.FormatCount(number);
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
    private static IReadOnlyList<string> DescribeTestRun(IReadOnlyList<TestReport> reports)
    {
        var start = reports.Min(report => report.TestDate);
        var end = reports.Max(CalculateEnd);
        var duration = Formatting.FormatDuration((end - start).TotalSeconds);
        var startText = Formatting.FormatUtcDate(start);
        var endText = Formatting.FormatUtcDate(end);
        var services = Formatting.FormatCount(reports.Count);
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

    private static DateTime CalculateEnd(TestReport report) => report.TestDate.AddSeconds(report.TotalRuntimeSeconds);
}
