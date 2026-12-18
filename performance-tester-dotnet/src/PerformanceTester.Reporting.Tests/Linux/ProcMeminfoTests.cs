using PerformanceTester.Functional;
using PerformanceTester.Reporting.Linux;

namespace PerformanceTester.Reporting.Tests.Linux;

public sealed class ProcMeminfoTests
{
    [Fact]
    public void Parse_ShouldGiveMemTotalInGbRoundedToTwoDecimals()
    {
        var expected = new RamInfo { TotalGb = 15.31 };

        var ram = ProcMeminfo.Parse(Samples.Meminfo).OrThrow();
        Assert.Equal(expected, ram);
    }

    [Theory]
    [InlineData("MemFree:        12000000 kB\n", "no MemTotal line")]
    [InlineData("MemTotal:       abc kB\n", "'abc', not a number of kB")]
    public void Parse_WithoutANumberForMemTotal_ShouldFail(string text, string expectedReason)
    {
        var parsed = ProcMeminfo.Parse(text);
        var failure = Assert.IsType<Result<RamInfo, string>.Failure>(parsed);
        Assert.Contains(expectedReason, failure.Error);
    }
}
