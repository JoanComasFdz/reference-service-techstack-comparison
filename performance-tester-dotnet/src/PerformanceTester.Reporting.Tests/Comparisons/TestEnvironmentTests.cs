using PerformanceTester.Reporting.Comparisons;

namespace PerformanceTester.Reporting.Tests.Comparisons;

public sealed class TestEnvironmentTests
{
    private static readonly Version Runtime = new(11, 0, 1);

    public sealed class Render
    {
        [Fact]
        public void AnyRuns_DescribesTheMachineAndTheRuns()
        {
            // The run ends when the last run ends: 3,665 s after the first one started, plus its 20 s.
            var first = Runs.Of("go", runtime: 30, cpu: 10);
            var later = first.TestDate.AddSeconds(3665);
            var second = Runs.Of("rust", runtime: 20, cpu: 10) with { TestDate = later };
            var reports = Runs.ToCompare(second, first);
            string[] expected =
            [
                "## Test Environment",
                "",
                "**Hardware & System:**",
                "- **CPU Model:** Test CPU",
                "- **CPU Cores:** 8 cores",
                "- **Total Memory:** 16.00 GB",
                "- **Platform:** Linux 6.18",
                "- **.NET Version:** 11.0.1",
                "- **Tester Commit:** not recorded",
                "",
                "**Storage:** Unable to retrieve disk information",
                "",
                "**Test Run Information:**",
                "- **Start Time:** 2026-12-17 09:05:07 UTC",
                "- **End Time:** 2026-12-17 10:06:32 UTC",
                "- **Total Duration:** 1h 1m 25s",
                "- **Number of Services Tested:** 2",
                "",
            ];

            var lines = Cultures.Under(Cultures.German, () => TestEnvironment.Render(reports, reports.Value[0], Runtime));
            Assert.Equal(expected, lines);
        }

        [Fact]
        public void UnderWsl2WithoutTheHost_SaysTheRamAndDrivesAreWsls()
        {
            var report = Runs.Of("go", runtime: 30, cpu: 10);
            var ram = new RamInfo { TotalGb = 15.31 };
            IReadOnlyList<DiskInfo> disks = [new DiskInfo { Name = "sdd", Size = "1.0T", Type = "SSD", Model = "Virtual Disk" }];
            var system = report.System with
            {
                WslVersion = "WSL2",
                OsRelease = "",
                Ram = ram,
                RamSource = HardwareSource.Wsl,
                Disks = disks,
                DisksSource = HardwareSource.Wsl,
            };
            var withSystem = report with { System = system };
            var reports = Runs.ToCompare(withSystem);
            string[] expected =
            [
                "- **Total Memory:** 15.31 GB (WSL's share, not the Windows host's)",
                "- **Platform:** Linux",
                "- **.NET Version:** 11.0.1",
                "- **Tester Commit:** not recorded",
                "",
                "**Storage (1 drive(s) seen by WSL, not the Windows host's):**",
            ];

            var lines = TestEnvironment.Render(reports, reports.Value[0], Runtime);
            Assert.Equal(expected, lines.Skip(5).Take(expected.Length));
        }

        [Fact]
        public void RamThatCouldNotBeRead_IsShownAsUnknown()
        {
            var report = Runs.Of("go", runtime: 30, cpu: 10);
            var system = report.System with { Ram = null };
            var withSystem = report with { System = system };
            var reports = Runs.ToCompare(withSystem);
            string[] expected = ["- **Total Memory:** Unknown"];

            var lines = TestEnvironment.Render(reports, reports.Value[0], Runtime);
            Assert.Equal(expected, lines.Skip(5).Take(expected.Length));
        }

        [Fact]
        public void UnderWsl_ListsTheWindowsHostsDrives()
        {
            var report = Runs.Of("go", runtime: 30, cpu: 10);
            var ram = new RamInfo { TotalGb = 31.25, Type = "DDR5", Speed = "5200 MHz", Manufacturer = "G.Skill" };
            IReadOnlyList<DiskInfo> disks =
            [
                new DiskInfo { Name = "Samsung", Size = "2.0T", Type = "SSD (NVMe)", Model = "990 PRO" },
                new DiskInfo { Name = "WD", Size = "500.0G", Type = "HDD" },
            ];
            var system = report.System with { WslVersion = "WSL2", OsRelease = "", Ram = ram, Disks = disks };
            var withSystem = report with { System = system };
            var reports = Runs.ToCompare(withSystem);
            string[] expected =
            [
                "- **Total Memory:** 31.25 GB DDR5 @ 5200 MHz",
                "- **Memory Manufacturer:** G.Skill",
                "- **Platform:** Linux",
                "- **.NET Version:** 11.0.1",
                "- **Tester Commit:** not recorded",
                "",
                "**Storage (2 physical drive(s) on Windows host):**",
                "",
                "**Drive 1:** Samsung",
                "- **Type:** SSD (NVMe)",
                "- **Model:** 990 PRO",
                "- **Capacity:** 2.0T",
                "",
                "**Drive 2:** WD",
                "- **Type:** HDD",
                "- **Capacity:** 500.0G",
                "",
            ];

            var lines = TestEnvironment.Render(reports, reports.Value[0], Runtime);
            Assert.Equal(expected, lines.Skip(5).Take(expected.Length));
        }
    }
}
