namespace PerformanceTester.SystemMonitoring;

/// <summary>
/// Where the tester read a part of the <see cref="Machine"/>, its RAM or its disks: under WSL2 they are the Windows
/// host's, unless PowerShell couldn't tell and WSL's own were read instead.
/// </summary>
public enum HardwareSource
{
    /// <summary>The machine the tester runs on, on Windows or on Linux outside WSL.</summary>
    ThisMachine,

    /// <summary>The Windows host, asked of PowerShell from WSL2.</summary>
    WindowsHost,

    /// <summary>WSL itself: under WSL2, its virtual machine's share, not the host's hardware.</summary>
    Wsl,
}
