namespace PerformanceTester.Reporting;

/// <summary>
/// The machine a test ran on, as SystemMonitoring's <c>IMachineDetector</c> detected it: written to the report's main file
/// (as the Python tester's <c>system_info.py</c> wrote it) and to the comparison's "Test Environment".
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
    /// "WSL1" or "WSL2" under WSL, otherwise null. Under WSL2, <see cref="Ram"/> and <see cref="Disks"/> are the Windows
    /// host's.
    /// </summary>
    public string? WslVersion { get; init; }

    /// <summary>
    /// CPU information.
    /// </summary>
    public required CpuInfo Cpu { get; init; }

    /// <summary>
    /// RAM information.
    /// </summary>
    public required RamInfo Ram { get; init; }

    /// <summary>
    /// The disks of 500 GB (GiB) or more: whole disks, not partitions; on Windows, not virtual ones. Empty when none
    /// could be listed.
    /// </summary>
    public required IReadOnlyList<DiskInfo> Disks { get; init; }
}
