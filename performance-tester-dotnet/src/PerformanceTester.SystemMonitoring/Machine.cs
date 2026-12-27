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
    /// "WSL1" or "WSL2" under WSL, otherwise none. Where <see cref="Ram"/> and <see cref="Disks"/> were read is
    /// <see cref="RamSource"/> and <see cref="DisksSource"/>.
    /// </summary>
    public Option<string> WslVersion { get; init; } = new Option<string>.None();

    /// <summary>
    /// CPU information.
    /// </summary>
    public required MachineCpu Cpu { get; init; }

    /// <summary>
    /// RAM information, or none when it couldn't be read.
    /// </summary>
    public required Option<MachineRam> Ram { get; init; }

    /// <summary>
    /// Where <see cref="Ram"/> was read, or, when it couldn't be, the last place asked.
    /// </summary>
    public required HardwareSource RamSource { get; init; }

    /// <summary>
    /// The disks of 500 GB (GiB) or more: whole disks, not partitions; on Windows, not virtual ones. Empty when none
    /// could be listed.
    /// </summary>
    public required IReadOnlyList<MachineDisk> Disks { get; init; }

    /// <summary>
    /// Where <see cref="Disks"/> were listed, or, when none could be, the last place asked.
    /// </summary>
    public required HardwareSource DisksSource { get; init; }
}
