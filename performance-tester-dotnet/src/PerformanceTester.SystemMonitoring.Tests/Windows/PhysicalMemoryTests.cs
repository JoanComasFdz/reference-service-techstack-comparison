using PerformanceTester.Functional;
using PerformanceTester.SystemMonitoring.Windows;

namespace PerformanceTester.SystemMonitoring.Tests.Windows;

public sealed class PhysicalMemoryTests
{
    [Fact]
    public void Parse_ShouldAddTheModulesAndDescribeTheFirst()
    {
        var expected = new MachineRam { TotalGb = 32.0, Speed = "5200 MHz", Type = "DDR5", Manufacturer = "G Skill Intl" };

        var ram = PhysicalMemory.Parse(Samples.TwoMemoryModules).OrThrow();
        Assert.Equal(expected, ram);
    }

    [Fact]
    public void Parse_WithOneModule_ShouldReadTheObject()
    {
        var expected = new MachineRam { TotalGb = 16.0, Speed = "6400 MHz", Type = "DDR4", Manufacturer = "Samsung" };

        var ram = PhysicalMemory.Parse(Samples.OneMemoryModule).OrThrow();
        Assert.Equal(expected, ram);
    }

    [Fact]
    public void Parse_InAVirtualMachine_ShouldKnowOnlyTheSize()
    {
        var expected = new MachineRam { TotalGb = 8.0 };

        var ram = PhysicalMemory.Parse(Samples.VirtualMemoryModule).OrThrow();
        Assert.Equal(expected, ram);
    }

    [Theory]
    [InlineData("not json", "didn't print JSON")]
    [InlineData("42", "printed no memory module")]
    public void Parse_WithoutAModule_ShouldFail(string output, string expectedReason)
    {
        var parsed = PhysicalMemory.Parse(output);
        var failure = Assert.IsType<Result<MachineRam, string>.Failure>(parsed);
        Assert.Contains(expectedReason, failure.Error);
    }

    [Fact]
    public void Parse_WithALineBreakInTheManufacturer_ShouldKeepItOnOneLine()
    {
        const string output = """{ "Capacity": 17179869184, "Speed": 6400, "SMBIOSMemoryType": 26, "Manufacturer": "Micron\r\nTechnology " }""";

        var ram = PhysicalMemory.Parse(output).OrThrow();
        Assert.Equal("Micron Technology", ram.Manufacturer);
    }
}
