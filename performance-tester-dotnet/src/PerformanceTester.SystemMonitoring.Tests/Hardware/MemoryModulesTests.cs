using PerformanceTester.Functional;
using PerformanceTester.SystemMonitoring.Hardware;

namespace PerformanceTester.SystemMonitoring.Tests.Hardware;

public sealed class MemoryModulesTests
{
    public sealed class ToMachineRam
    {
        [Fact]
        public void SeveralModules_AddsThemAndDescribesTheFirst()
        {
            var kingston = new Option<string>.Some("Kingston \n");
            var other = new Option<string>.Some("Other");
            var first = new MemoryModule(17179869184, 4800, 34, kingston);
            var second = new MemoryModule(8589934592, 5600, 26, other);
            IReadOnlyList<MemoryModule> modules = [first, second];
            var expected = new MachineRam { TotalGb = 24.0, Speed = "4800 MHz", Type = "DDR5", Manufacturer = "Kingston" };

            var ram = MemoryModules.ToMachineRam(modules, "WMI").OrThrow();
            Assert.Equal(expected, ram);
        }

        [Fact]
        public void ASpeedOf0AndAnUnknownType_LeavesThemOut()
        {
            var none = new Option<string>.None();
            var module = new MemoryModule(17179869184, 0, 0, none);
            IReadOnlyList<MemoryModule> modules = [module];
            var expected = new MachineRam { TotalGb = 16.0 };

            var ram = MemoryModules.ToMachineRam(modules, "WMI").OrThrow();
            Assert.Equal(expected, ram);
        }

        [Fact]
        public void NoModule_FailsNamingWhoListedThem()
        {
            var ram = MemoryModules.ToMachineRam([], "WMI");
            var failure = Assert.IsType<Result<MachineRam, string>.Failure>(ram);
            Assert.Equal("WMI listed no memory module", failure.Error);
        }
    }
}
