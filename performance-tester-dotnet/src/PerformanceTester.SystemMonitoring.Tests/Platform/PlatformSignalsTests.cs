using PerformanceTester.SystemMonitoring.Platform;

namespace PerformanceTester.SystemMonitoring.Tests.Platform;

public sealed class PlatformSignalsTests
{
    public sealed class IsContainerCgroup
    {
        [Theory]
        [InlineData("0::/docker/3f2a1b...", true)]
        [InlineData("0::/system.slice/containerd.service", true)]
        [InlineData("11:memory:/kubepods/besteffort/pod123", true)]
        [InlineData("0::/lxc/web01", true)]
        [InlineData("0::/init.scope", false)]
        public void AContainerRuntime_IsSpotted(string cgroup, bool expected)
        {
            var isContainer = PlatformSignals.IsContainerCgroup(cgroup);
            Assert.Equal(expected, isContainer);
        }
    }
}
