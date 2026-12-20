namespace PerformanceTester.SystemMonitoring.Tests.Windows;

/// <summary>
/// What PowerShell prints for the detector's queries, in the shape <c>ConvertTo-Json</c> prints it.
/// </summary>
internal static class Samples
{
    /// <summary>
    /// <c>Get-PhysicalDisk</c> on a desktop: an NVMe SSD, a SATA HDD, WSL's virtual disk, a USB stick and an unnamed
    /// storage-class-memory drive.
    /// </summary>
    public const string PhysicalDisks =
        """
        [
            {
                "FriendlyName":  "Samsung SSD 990 PRO 2TB",
                "Size":  2000398934016,
                "MediaType":  "SSD",
                "BusType":  "NVMe"
            },
            {
                "FriendlyName":  "WDC WD40EZAZ-00SF3B0",
                "Size":  4000787030016,
                "MediaType":  "HDD",
                "BusType":  "SATA"
            },
            {
                "FriendlyName":  "Msft Virtual Disk",
                "Size":  1099511627776,
                "MediaType":  "Unspecified",
                "BusType":  "File Backed Virtual"
            },
            {
                "FriendlyName":  "SanDisk Ultra",
                "Size":  128043712512,
                "MediaType":  "Unspecified",
                "BusType":  "USB"
            },
            {
                "FriendlyName":  null,
                "Size":  1000204886016,
                "MediaType":  "SCM",
                "BusType":  "RAID"
            }
        ]
        """;

    /// <summary><c>Get-PhysicalDisk</c> on a laptop with one disk: an object, not an array.</summary>
    public const string OnePhysicalDisk =
        """
        {
            "FriendlyName":  "KINGSTON SNV2S1000G",
            "Size":  1000204886016,
            "MediaType":  "SSD",
            "BusType":  "NVMe"
        }
        """;

    /// <summary><c>Get-PhysicalDisk</c> with the media and bus types as the storage module's numbers (4 is SSD, 11 SATA).</summary>
    public const string PhysicalDiskAsNumbers =
        """
        [ { "FriendlyName": "Samsung SSD 870 EVO 1TB", "Size": 1000204886016, "MediaType": 4, "BusType": 11 } ]
        """;

    /// <summary><c>Win32_PhysicalMemory</c> with two DDR5 modules.</summary>
    public const string TwoMemoryModules =
        """
        [
            {
                "Capacity":  17179869184,
                "Speed":  5200,
                "SMBIOSMemoryType":  34,
                "Manufacturer":  "G Skill Intl "
            },
            {
                "Capacity":  17179869184,
                "Speed":  5200,
                "SMBIOSMemoryType":  34,
                "Manufacturer":  "G Skill Intl "
            }
        ]
        """;

    /// <summary><c>Win32_PhysicalMemory</c> with one module: an object, not an array.</summary>
    public const string OneMemoryModule =
        """
        {
            "Capacity":  17179869184,
            "Speed":  6400,
            "SMBIOSMemoryType":  26,
            "Manufacturer":  "Samsung"
        }
        """;

    /// <summary><c>Win32_PhysicalMemory</c> in a virtual machine, which knows only the capacity.</summary>
    public const string VirtualMemoryModule =
        """
        [ { "Capacity": 8589934592, "Speed": null, "SMBIOSMemoryType": 0, "Manufacturer": null } ]
        """;
}
