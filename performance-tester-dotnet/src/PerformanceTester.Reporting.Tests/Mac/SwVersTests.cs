using PerformanceTester.Functional;
using PerformanceTester.Reporting.Mac;

namespace PerformanceTester.Reporting.Tests.Mac;

public sealed class SwVersTests
{
    [Fact]
    public void Release_ShouldNameMacOSAndItsVersion()
    {
        var release = SwVers.Release("15.2\n").OrThrow();
        Assert.Equal("macOS 15.2", release);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n")]
    public void Release_WhenNothingWasPrinted_ShouldFail(string output)
    {
        var parsed = SwVers.Release(output);
        Assert.IsType<Result<string, string>.Failure>(parsed);
    }
}
