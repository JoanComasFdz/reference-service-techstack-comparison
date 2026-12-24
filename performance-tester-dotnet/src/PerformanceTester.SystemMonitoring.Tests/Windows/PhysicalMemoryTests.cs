using PerformanceTester.Functional;
using PerformanceTester.SystemMonitoring.Windows;

namespace PerformanceTester.SystemMonitoring.Tests.Windows;

public sealed class PhysicalMemoryTests
{
    public sealed class Parse
    {
        [Fact]
        public void SeveralModules_AddsThemAndDescribesTheFirst()
        {
            var expected = new MachineRam { TotalGb = 32.0, Speed = "5200 MHz", Type = "DDR5", Manufacturer = "G Skill Intl" };

            var ram = PhysicalMemory.Parse(Samples.TwoMemoryModules).OrThrow();
            Assert.Equal(expected, ram);
        }

        [Fact]
        public void OneModule_ReadsTheObject()
        {
            var expected = new MachineRam { TotalGb = 16.0, Speed = "6400 MHz", Type = "DDR4", Manufacturer = "Samsung" };

            var ram = PhysicalMemory.Parse(Samples.OneMemoryModule).OrThrow();
            Assert.Equal(expected, ram);
        }

        [Fact]
        public void InAVirtualMachine_KnowsOnlyTheSize()
        {
            var expected = new MachineRam { TotalGb = 8.0 };

            var ram = PhysicalMemory.Parse(Samples.VirtualMemoryModule).OrThrow();
            Assert.Equal(expected, ram);
        }

        [Theory]
        [InlineData("not json", "didn't print JSON")]
        [InlineData("42", "printed no memory module")]
        public void WithoutAModule_Fails(string output, string expectedReason)
        {
            var parsed = PhysicalMemory.Parse(output);
            var failure = Assert.IsType<Result<MachineRam, string>.Failure>(parsed);
            Assert.Contains(expectedReason, failure.Error);
        }

        [Fact]
        public void ALineBreakInTheManufacturer_KeepsItOnOneLine()
        {
            const string output = """{ "Capacity": 17179869184, "Speed": 6400, "SMBIOSMemoryType": 26, "Manufacturer": "Micron\r\nTechnology " }""";

            var ram = PhysicalMemory.Parse(output).OrThrow();
            Assert.Equal("Micron Technology", ram.Manufacturer);
        }
    }
}
