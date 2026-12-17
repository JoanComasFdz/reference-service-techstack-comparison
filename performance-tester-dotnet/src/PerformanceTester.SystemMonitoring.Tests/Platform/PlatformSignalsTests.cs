using PerformanceTester.SystemMonitoring.Platform;

namespace PerformanceTester.SystemMonitoring.Tests.Platform;

public sealed class PlatformSignalsTests
{
    [Theory]
    [InlineData("Linux version 5.15.153.1-microsoft-standard-WSL2 (root@...) #1 SMP", true)]
    [InlineData("Linux version 6.6.36.3-microsoft-standard-WSL2", true)]
    [InlineData("Linux version 6.8.0-45-generic (buildd@lcy02-amd64-075) (gcc 13.2.0)", false)]
    public void IsWsl2Kernel_ShouldSpotMicrosoftsKernel(string procVersion, bool expected)
    {
        var isWsl2 = PlatformSignals.IsWsl2Kernel(procVersion);
        Assert.Equal(expected, isWsl2);
    }

    [Theory]
    [InlineData("0::/docker/3f2a1b...", true)]
    [InlineData("0::/system.slice/containerd.service", true)]
    [InlineData("11:memory:/kubepods/besteffort/pod123", true)]
    [InlineData("0::/lxc/web01", true)]
    [InlineData("0::/init.scope", false)]
    public void IsContainerCgroup_ShouldSpotContainerRuntimes(string cgroup, bool expected)
    {
        var isContainer = PlatformSignals.IsContainerCgroup(cgroup);
        Assert.Equal(expected, isContainer);
    }
}
