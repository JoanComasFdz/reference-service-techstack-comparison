using PerformanceTester.Functional;
using PerformanceTester.Reporting.Mac;

namespace PerformanceTester.Reporting.Tests.Mac;

public sealed class SysctlTests
{
    private const string AppleSilicon = "machdep.cpu.brand_string: Apple M3 Pro\nhw.packages: 1\nhw.memsize: 38654705664\n";

    [Fact]
    public void Arguments_ShouldAskForTheModelThePackagesAndTheMemory()
    {
        Assert.Equal("sysctl", Sysctl.FileName);
        Assert.Equal("machdep.cpu.brand_string hw.packages hw.memsize", Sysctl.Arguments);
    }

    [Fact]
    public void Cpu_ShouldGiveTheModelAndThePackages()
    {
        var expected = new CpuInfo { Model = "Apple M3 Pro", LogicalProcessors = 12, PhysicalProcessors = 1 };

        var cpu = Sysctl.Cpu(AppleSilicon, 12);
        Assert.Equal(expected, cpu);
    }

    [Theory]
    [InlineData("hw.memsize: 1\n")]
    [InlineData("machdep.cpu.brand_string: \t\nhw.packages: none\n")]
    public void Cpu_WithoutAModelOrPackages_ShouldBeAnUnknownCpuInOnePackage(string output)
    {
        var expected = new CpuInfo { Model = "Unknown CPU", LogicalProcessors = 8, PhysicalProcessors = 1 };

        var cpu = Sysctl.Cpu(output, 8);
        Assert.Equal(expected, cpu);
    }

    [Fact]
    public void Ram_ShouldGiveTheMemoryInGbRoundedToTwoDecimals()
    {
        var expected = new RamInfo { TotalGb = 36.0 };

        var ram = Sysctl.Ram(AppleSilicon).OrThrow();
        Assert.Equal(expected, ram);
    }

    [Theory]
    [InlineData("hw.packages: 1\n")]
    [InlineData("hw.memsize: lots\n")]
    [InlineData("hw.memsize: 0\n")]
    public void Ram_WithoutAPositiveMemsize_ShouldFail(string output)
    {
        var parsed = Sysctl.Ram(output);
        var failure = Assert.IsType<Result<RamInfo, string>.Failure>(parsed);
        Assert.Contains("hw.memsize", failure.Error);
    }
}
