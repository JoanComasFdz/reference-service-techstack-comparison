using PerformanceTester.Functional;

namespace PerformanceTester.SystemMonitoring;

/// <summary>
/// Physical disk hardware information.
/// </summary>
public sealed record MachineDisk
{
    /// <summary>
    /// On Windows (and the Windows host under WSL2), its name, usually the model ("Samsung SSD 990 PRO 2TB"), or
    /// "Unknown Disk"; on Linux, its device ("nvme0n1").
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The size with one decimal and a point in every culture: "931.5G" below 1000 GB (GiB), "1.9T" from there, where
    /// T is 1000 GiB.
    /// </summary>
    public required string Size { get; init; }

    /// <summary>
    /// Its type: "SSD (NVMe)", "HDD (SATA)", "SSD" from Windows; on Linux guessed from the device's name ("NVMe SSD",
    /// "SSD/HDD", "HDD"); "Unknown" when nothing tells it.
    /// </summary>
    public required string Type { get; init; }

    /// <summary>
    /// Its model on Windows, or none when it isn't known (always on Linux).
    /// </summary>
    public Option<string> Model { get; init; } = new Option<string>.None();
}
