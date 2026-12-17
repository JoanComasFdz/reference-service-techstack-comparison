namespace PerformanceTester.SystemMonitoring.Platform;

/// <summary>
/// What the operating system's files say about where the tester runs.
/// </summary>
internal static class PlatformSignals
{
    private static readonly string[] ContainerRuntimes = ["docker", "containerd", "kubepods", "lxc"];

    /// <summary>Whether <c>/proc/version</c>'s text names a WSL kernel ("microsoft" or "wsl").</summary>
    public static bool IsWsl2Kernel(string procVersion) =>
        procVersion.Contains("microsoft", StringComparison.OrdinalIgnoreCase)
        || procVersion.Contains("wsl", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether <c>/proc/1/cgroup</c>'s text names a container runtime (Docker, containerd, Kubernetes, LXC).</summary>
    public static bool IsContainerCgroup(string cgroup) =>
        ContainerRuntimes.Any(runtime => cgroup.Contains(runtime, StringComparison.OrdinalIgnoreCase));
}
