namespace PerformanceTester.Reporting.IntegrationTests.Builders;

/// <summary>
/// Builder for system information objects.
/// </summary>
internal static class SystemInfoBuilder
{
    /// <summary>
    /// Creates SystemInfo with Intel i9-13900K specifications.
    /// Matches the hardware specs used in original test helper methods.
    /// </summary>
    public static SystemInfo CreateIntelI9()
    {
        return new SystemInfo
        {
            Os = "Linux",
            OsRelease = "6.6.87.2-microsoft-standard-WSL2",
            OsVersion = "#1 SMP Wed Aug 14 21:50:04 UTC 2024",
            WslVersion = "WSL2",
            Cpu = new CpuInfo
            {
                Model = "Intel(R) Core(TM) i9-13900K CPU @ 3.00GHz",
                LogicalProcessors = 8,
                PhysicalProcessors = 4,
                SpeedMhz = 4200.00
            },
            Ram = new RamInfo
            {
                TotalGb = 32.00,
                Speed = "3600 MHz",
                Type = "DDR4",
                Manufacturer = "SK Hynix"
            },
            Disks = new List<DiskInfo>
            {
                new DiskInfo
                {
                    Name = "Samsung 980 Pro",
                    Size = "2.0T",
                    Type = "SSD (NVMe)",
                    Model = "Samsung 980 Pro"
                }
            }
        };
    }

    /// <summary>
    /// Creates SystemInfo with AMD Ryzen 9 7950X specifications.
    /// </summary>
    public static SystemInfo CreateDefault()
    {
        return new SystemInfo
        {
            Os = "Linux",
            OsRelease = "6.6.87.2-microsoft-standard-WSL2",
            OsVersion = "#1 SMP Wed Aug 14 21:50:04 UTC 2024",
            WslVersion = "WSL2",
            Cpu = new CpuInfo
            {
                Model = "AMD Ryzen 9 7950X 16-Core Processor",
                LogicalProcessors = 32,
                PhysicalProcessors = 1,
                SpeedMhz = 4500.0
            },
            Ram = new RamInfo
            {
                TotalGb = 64.00,
                Speed = "5200 MHz",
                Type = "DDR5",
                Manufacturer = "G.Skill"
            },
            Disks = new List<DiskInfo>
            {
                new DiskInfo
                {
                    Name = "Samsung 990 PRO",
                    Size = "2.0T",
                    Type = "SSD (NVMe)",
                    Model = "Samsung 990 PRO 2TB"
                }
            }
        };
    }
}
