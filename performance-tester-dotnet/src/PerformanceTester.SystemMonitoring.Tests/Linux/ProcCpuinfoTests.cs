using PerformanceTester.SystemMonitoring.Linux;

namespace PerformanceTester.SystemMonitoring.Tests.Linux;

public sealed class ProcCpuinfoTests
{
    public sealed class Parse
    {
        [Fact]
        public void AnX86Machine_ReadsTheModelTheSpeedAndThePackages()
        {
            var expected = new MachineCpu { Model = "Intel(R) Core(TM) Ultra 7 255H", LogicalProcessors = 16, PhysicalProcessors = 1, SpeedMhz = 3686.4 };

            var cpu = ProcCpuinfo.Parse(Samples.CpuinfoWsl2, 16);
            Assert.Equal(expected, cpu);
        }

        [Fact]
        public void AnyCulture_ReadsTheSpeedWithAPoint()
        {
            var cpu = Cultures.Under(Cultures.German, () => ProcCpuinfo.Parse(Samples.CpuinfoWsl2, 16));
            Assert.Equal(3686.4, cpu.SpeedMhz);
        }

        [Fact]
        public void SeveralSockets_CountsEachOnceAndTakesTheFirstSpeed()
        {
            var expected = new MachineCpu { Model = "Intel(R) Xeon(R) Gold 6248 CPU @ 2.50GHz", LogicalProcessors = 2, PhysicalProcessors = 2, SpeedMhz = 1000.112 };

            var cpu = ProcCpuinfo.Parse(Samples.CpuinfoTwoSockets, 2);
            Assert.Equal(expected, cpu);
        }

        [Fact]
        public void Arm_LeavesTheModelAndSpeedUnknownWithOnePackage()
        {
            var expected = new MachineCpu { Model = "Unknown CPU", LogicalProcessors = 4, PhysicalProcessors = 1 };

            var cpu = ProcCpuinfo.Parse(Samples.CpuinfoArm, 4);
            Assert.Equal(expected, cpu);
        }

        [Fact]
        public void WindowsLineEndings_KeepsThemOutOfTheModel()
        {
            const string text = "processor\t: 0\r\nmodel name\t: AMD Ryzen 9 7950X 16-Core Processor\r\ncpu MHz\t\t: 4500.000\r\n";

            var cpu = ProcCpuinfo.Parse(text, 32);
            Assert.Equal("AMD Ryzen 9 7950X 16-Core Processor", cpu.Model);
        }

        [Fact]
        public void ASpeedThatIsNotANumber_IsSkipped()
        {
            const string text = "cpu MHz\t\t: unknown\ncpu MHz\t\t: 2300.000\n";

            var cpu = ProcCpuinfo.Parse(text, 1);
            Assert.Equal(2300.0, cpu.SpeedMhz);
        }

        [Fact]
        public void AControlCharacterInTheModel_ReplacesItWithASpace()
        {
            const string text = "model name\t: AMD Ryzen\t9 7950X\u000716-Core Processor\n";

            var cpu = ProcCpuinfo.Parse(text, 32);
            Assert.Equal("AMD Ryzen 9 7950X 16-Core Processor", cpu.Model);
        }
    }
}
