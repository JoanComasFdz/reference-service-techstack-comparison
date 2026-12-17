using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ProcessFinding;

namespace PerformanceTester.Infrastructure.Tests.ProcessFinding;

public sealed class SupportedPlatformTests
{
    [Fact]
    public void Of_OnLinux_ShouldBeLinux()
    {
        var platform = SupportedPlatform.Of(isLinux: true, isWindows: false, "Ubuntu 24.04").OrThrow();
        Assert.IsType<SupportedPlatform.Linux>(platform);
    }

    [Fact]
    public void Of_OnWindows_ShouldBeWindows()
    {
        var platform = SupportedPlatform.Of(isLinux: false, isWindows: true, "Microsoft Windows 11").OrThrow();
        Assert.IsType<SupportedPlatform.Windows>(platform);
    }

    [Fact]
    public void Of_OnAnotherPlatform_ShouldFailNamingIt()
    {
        var detected = SupportedPlatform.Of(isLinux: false, isWindows: false, "Darwin 24.1.0");
        var failure = Assert.IsType<Result<SupportedPlatform, string>.Failure>(detected);
        Assert.Equal("Platform Darwin 24.1.0 is not supported. Only Linux and Windows are supported.", failure.Error);
    }
}
