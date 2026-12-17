using PerformanceTester.Reporting.Linux;
using PerformanceTester.Reporting.Tests.Comparisons;

namespace PerformanceTester.Reporting.Tests.Linux;

public sealed class ProcCpuinfoTests
{
    [Fact]
    public void Parse_ShouldReadTheModelTheSpeedAndThePackages()
    {
        var expected = new CpuInfo { Model = "Intel(R) Core(TM) Ultra 7 255H", LogicalProcessors = 16, PhysicalProcessors = 1, SpeedMhz = 3686.4 };

        var cpu = ProcCpuinfo.Parse(Samples.CpuinfoWsl2, 16);
        Assert.Equal(expected, cpu);
    }

    [Fact]
    public void Parse_ShouldReadTheSpeedWithAPointWhateverTheCulture()
    {
        var cpu = Cultures.Under(Cultures.German, () => ProcCpuinfo.Parse(Samples.CpuinfoWsl2, 16));
        Assert.Equal(3686.4, cpu.SpeedMhz);
    }

    [Fact]
    public void Parse_ShouldCountEachSocketOnceAndTakeTheFirstSpeed()
    {
        var expected = new CpuInfo { Model = "Intel(R) Xeon(R) Gold 6248 CPU @ 2.50GHz", LogicalProcessors = 2, PhysicalProcessors = 2, SpeedMhz = 1000.112 };

        var cpu = ProcCpuinfo.Parse(Samples.CpuinfoTwoSockets, 2);
        Assert.Equal(expected, cpu);
    }

    [Fact]
    public void Parse_OnArm_ShouldLeaveTheModelAndSpeedUnknownWithOnePackage()
    {
        var expected = new CpuInfo { Model = "Unknown CPU", LogicalProcessors = 4, PhysicalProcessors = 1 };

        var cpu = ProcCpuinfo.Parse(Samples.CpuinfoArm, 4);
        Assert.Equal(expected, cpu);
    }

    [Fact]
    public void Parse_WithWindowsLineEndings_ShouldKeepThemOutOfTheModel()
    {
        const string text = "processor\t: 0\r\nmodel name\t: AMD Ryzen 9 7950X 16-Core Processor\r\ncpu MHz\t\t: 4500.000\r\n";

        var cpu = ProcCpuinfo.Parse(text, 32);
        Assert.Equal("AMD Ryzen 9 7950X 16-Core Processor", cpu.Model);
    }

    [Fact]
    public void Parse_ShouldSkipASpeedThatIsNotANumber()
    {
        const string text = "cpu MHz\t\t: unknown\ncpu MHz\t\t: 2300.000\n";

        var cpu = ProcCpuinfo.Parse(text, 1);
        Assert.Equal(2300.0, cpu.SpeedMhz);
    }

    [Fact]
    public void Parse_WithAControlCharacterInTheModel_ShouldReplaceItWithASpace()
    {
        const string text = "model name\t: AMD Ryzen\t9 7950X\u000716-Core Processor\n";

        var cpu = ProcCpuinfo.Parse(text, 32);
        Assert.Equal("AMD Ryzen 9 7950X 16-Core Processor", cpu.Model);
    }
}
