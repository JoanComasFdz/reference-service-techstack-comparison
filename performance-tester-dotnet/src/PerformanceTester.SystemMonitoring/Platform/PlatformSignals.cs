namespace PerformanceTester.SystemMonitoring.Platform;

/// <summary>
/// Whether the tester runs in a container, from <c>/proc/1/cgroup</c>. Whether it runs in WSL is
/// <see cref="WslKernel"/>'s.
/// </summary>
internal static class PlatformSignals
{
    private static readonly string[] ContainerRuntimes = ["docker", "containerd", "kubepods", "lxc"];

    /// <summary>Whether <c>/proc/1/cgroup</c>'s text names a container runtime (Docker, containerd, Kubernetes, LXC).</summary>
    public static bool IsContainerCgroup(string cgroup) =>
        ContainerRuntimes.Any(runtime => cgroup.Contains(runtime, StringComparison.OrdinalIgnoreCase));
}
