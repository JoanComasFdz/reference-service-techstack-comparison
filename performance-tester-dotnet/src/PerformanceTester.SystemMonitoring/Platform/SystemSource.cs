using Dunet;

namespace PerformanceTester.SystemMonitoring.Platform;

/// <summary>
/// Where the monitor reads the system's CPU and memory. Chosen once, when the slice is registered.
/// </summary>
[Union]
internal partial record SystemSource
{
    /// <summary><c>/proc/stat</c> and <c>/proc/meminfo</c>: Linux, and any container (which measures the container).</summary>
    partial record Proc;

    /// <summary>
    /// PowerShell queries of the Windows host: on Windows, and from WSL2 when PowerShell can be run, because WSL's
    /// <c>/proc</c> only sees the WSL virtual machine.
    /// </summary>
    partial record WindowsHost(string PowerShellPath);

    /// <summary>The Mach host statistics: macOS, which has no <c>/proc</c>.</summary>
    partial record MacHost;

    /// <summary>A short description for the logs.</summary>
    public string Describe() =>
        Match(
            proc => "/proc (Linux or container)",
            windowsHost => $"the Windows host, through {windowsHost.PowerShellPath}",
            macHost => "the Mach host statistics (macOS)");
}
