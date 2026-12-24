using PerformanceTester.Functional;
using PerformanceTester.SystemMonitoring.Platform;
using PerformanceTester.SystemMonitoring.Tests.Linux;

namespace PerformanceTester.SystemMonitoring.Tests.Platform;

public sealed class WslKernelTests
{
    [Theory]
    [InlineData(Samples.VersionWsl2, false, "WSL2")]
    [InlineData(Samples.VersionWsl1, false, "WSL1")]
    [InlineData(Samples.VersionWsl1, true, "WSL2")]
    public void ReadVersion_OnAMicrosoftKernel_ShouldTellWsl1FromWsl2(string procVersion, bool runWslExists, string expected)
    {
        var version = WslKernel.ReadVersion(procVersion, runWslExists);
        var some = Assert.IsType<Option<string>.Some>(version);
        Assert.Equal(expected, some.Value);
    }

    [Fact]
    public void ReadVersion_OnAnotherKernel_ShouldBeNone()
    {
        var version = WslKernel.ReadVersion(Samples.VersionUbuntu, runWslExists: true);
        Assert.IsType<Option<string>.None>(version);
    }

    [Fact]
    public void IsWsl2_ShouldHoldForWsl2()
    {
        var wsl2 = new Option<string>.Some("WSL2");

        var isWsl2 = WslKernel.IsWsl2(wsl2);
        Assert.True(isWsl2);
    }

    [Fact]
    public void IsWsl2_ShouldNotHoldForWsl1()
    {
        var wsl1 = new Option<string>.Some("WSL1");

        var isWsl2 = WslKernel.IsWsl2(wsl1);
        Assert.False(isWsl2);
    }

    [Fact]
    public void IsWsl2_ShouldNotHoldOutsideWsl()
    {
        var none = new Option<string>.None();

        var isWsl2 = WslKernel.IsWsl2(none);
        Assert.False(isWsl2);
    }
}
