using PerformanceTester.Functional;

namespace PerformanceTester.SystemMonitoring;

/// <summary>
/// The machine the tester runs on, as <see cref="IMachineDetector"/> detected it. Orchestration copies it into the
/// report's <c>SystemInfo</c>.
/// </summary>
public sealed record Machine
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
    /// "WSL1" or "WSL2" under WSL, otherwise none. Under WSL2, <see cref="Ram"/> and <see cref="Disks"/> are the Windows
    /// host's.
    /// </summary>
    public Option<string> WslVersion { get; init; } = new Option<string>.None();

    /// <summary>
    /// CPU information.
    /// </summary>
    public required MachineCpu Cpu { get; init; }

    /// <summary>
    /// RAM information.
    /// </summary>
    public required MachineRam Ram { get; init; }

    /// <summary>
    /// The disks of 500 GB (GiB) or more: whole disks, not partitions; on Windows, not virtual ones. Empty when none
    /// could be listed.
    /// </summary>
    public required IReadOnlyList<MachineDisk> Disks { get; init; }
}
