using PerformanceTester.Functional;

namespace PerformanceTester.SystemMonitoring.Platform;

/// <summary>
/// What <see cref="PlatformDetection.Detect"/> found: where to read the metrics, and the WSL version ("WSL1", "WSL2")
/// when the tester runs in WSL.
/// </summary>
internal sealed record DetectedPlatform(SystemSource Source, Option<string> WslVersion)
{
    /// <summary>Whether the tester runs in WSL2, where the RAM and disks are the Windows host's.</summary>
    public bool IsWsl2 => WslKernel.IsWsl2(WslVersion);
}
