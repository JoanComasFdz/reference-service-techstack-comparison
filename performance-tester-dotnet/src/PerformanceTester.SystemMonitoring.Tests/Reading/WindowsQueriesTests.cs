using PerformanceTester.Functional;
using PerformanceTester.SystemMonitoring.Reading;

namespace PerformanceTester.SystemMonitoring.Tests.Reading;

public sealed class WindowsQueriesTests
{
    [Theory]
    [InlineData("37\r\n", 37.0)]
    [InlineData("20\r\n41\r\n", 30.5)]         // two processors: the average
    [InlineData("10\r\n\r\n11\r\n12\r\n", 11.0)]
    public void ParseCpu_ShouldAverageTheProcessorsLoads(string output, double expected)
    {
        var load = WindowsQueries.ParseCpu(output).OrThrow();
        Assert.Equal(expected, load);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Get-CimInstance : access denied\r\n")]
    public void ParseCpu_WithoutANumber_ShouldFail(string output)
    {
        var parsed = WindowsQueries.ParseCpu(output);
        Assert.IsType<Result<double, string>.Failure>(parsed);
    }

    [Fact]
    public void ParseMemory_ShouldReadTotalAndFreeKilobytes()
    {
        // 32000 MB in total, 8000 MB free: 24000 MB (75 %) used.
        var expected = new MemoryUsage(32000.0, 24000.0, 75.0);

        var usage = WindowsQueries.ParseMemory("32768000,8192000\r\n").OrThrow();
        Assert.Equal(expected, usage);
    }

    [Theory]
    [InlineData("32768000\r\n")]
    [InlineData("32768000,8192000,1\r\n")]
    [InlineData("lots,some\r\n")]
    [InlineData("0,0\r\n")]
    public void ParseMemory_UnlessExactlyTwoNumbersWithAPositiveTotal_ShouldFail(string output)
    {
        var parsed = WindowsQueries.ParseMemory(output);
        Assert.IsType<Result<MemoryUsage, string>.Failure>(parsed);
    }
}
