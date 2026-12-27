namespace PerformanceTester.Reporting;

/// <summary>
/// The machine a test ran on, as SystemMonitoring's <c>IMachineDetector</c> detected it: written to the report and to
/// the comparison's "Test Environment".
/// </summary>
/// <remarks>
/// Its optional values are <c>null</c>, not <c>Option</c>: this record is the report file's JSON, where a null is left
/// out.
/// </remarks>
public sealed record SystemInfo
{
    /// <summary>
    /// Operating system name (e.g., "Windows", "Linux").
    /// </summary>
    public required string Os { get; init; }

    /// <summary>
    /// On Linux, the distribution ("Ubuntu 24.04.5 LTS"), or the kernel's version when <c>/etc/os-release</c> doesn't
    /// name one; on Windows, its version ("10.0.26100.0").
    /// </summary>
    public required string OsRelease { get; init; }

    /// <summary>
    /// The runtime's description of the operating system's version ("Unix 6.6.87.2", "Microsoft Windows NT 10.0.26100.0").
    /// </summary>
    public required string OsVersion { get; init; }

    /// <summary>
    /// "WSL1" or "WSL2" under WSL, otherwise null. Where <see cref="Ram"/> and <see cref="Disks"/> were read is
    /// <see cref="RamSource"/> and <see cref="DisksSource"/>.
    /// </summary>
    public string? WslVersion { get; init; }

    /// <summary>
    /// CPU information.
    /// </summary>
    public required CpuInfo Cpu { get; init; }

    /// <summary>
    /// RAM information, or null when it couldn't be read. A report written before December 2026 has a
    /// <see cref="RamInfo.TotalGb"/> of 0 instead.
    /// </summary>
    public RamInfo? Ram { get; init; }

    /// <summary>
    /// Where <see cref="Ram"/> was read, or, when it couldn't be, the last place asked; null in a report written before
    /// December 2026.
    /// </summary>
    public HardwareSource? RamSource { get; init; }

    /// <summary>
    /// The disks of 500 GB (GiB) or more: whole disks, not partitions; on Windows, not virtual ones. Empty when none
    /// could be listed.
    /// </summary>
    public required IReadOnlyList<DiskInfo> Disks { get; init; }

    /// <summary>
    /// Where <see cref="Disks"/> were listed, or, when none could be, the last place asked; null in a report written
    /// before December 2026.
    /// </summary>
    public HardwareSource? DisksSource { get; init; }
}
