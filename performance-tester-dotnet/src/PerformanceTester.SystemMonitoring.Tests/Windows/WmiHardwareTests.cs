using PerformanceTester.Functional;
using PerformanceTester.SystemMonitoring.Windows;

namespace PerformanceTester.SystemMonitoring.Tests.Windows;

public sealed class WmiHardwareTests
{
    private static readonly Option<string> None = new Option<string>.None();

    public sealed class ToMachineCpu
    {
        [Fact]
        public void AProcessor_ReadsTheModelTheCoresAndTheSpeed()
        {
            var name = new Option<string>.Some("AMD Ryzen 9 7950X 16-Core Processor    ");
            var cores = new Option<string>.Some("16");
            var speed = new Option<string>.Some("4501");
            var wmiProcessor = new WmiProcessor(name, cores, speed);
            var processor = new Option<WmiProcessor>.Some(wmiProcessor);
            var expected = new MachineCpu { Model = "AMD Ryzen 9 7950X 16-Core Processor", LogicalProcessors = 32, PhysicalProcessors = 16, SpeedMhz = 4501 };

            var cpu = WmiHardware.ToMachineCpu(processor, 32);
            Assert.Equal(expected, cpu);
        }

        [Fact]
        public void WithoutAnything_IsUndetected()
        {
            var empty = new WmiProcessor(None, None, None);
            var processor = new Option<WmiProcessor>.Some(empty);
            var noProcessor = new Option<WmiProcessor>.None();
            var expected = new MachineCpu { Model = "Unknown CPU", LogicalProcessors = 8, PhysicalProcessors = 1 };

            var cpu = WmiHardware.ToMachineCpu(processor, 8);
            var undetected = WmiHardware.ToMachineCpu(noProcessor, 8);
            Assert.Equal(expected, cpu);
            Assert.Equal(expected, undetected);
        }
    }

    public sealed class ParseRam
    {
        [Fact]
        public void SeveralModules_AddsThemAndDescribesTheFirst()
        {
            var speed = new Option<string>.Some("4800");
            var type = new Option<string>.Some("34");
            var manufacturer = new Option<string>.Some("Kingston ");
            var module = new WmiMemoryModule(17179869184, speed, type, manufacturer);
            IReadOnlyList<WmiMemoryModule> modules = [module, module];
            var expected = new MachineRam { TotalGb = 32.0, Speed = "4800 MHz", Type = "DDR5", Manufacturer = "Kingston" };

            var ram = WmiHardware.ParseRam(modules).OrThrow();
            Assert.Equal(expected, ram);
        }

        [Fact]
        public void ASpeedOf0OrNotANumber_LeavesTheSpeedAndTypeOut()
        {
            // As from PowerShell: both paths describe the modules with MemoryModules.
            var zero = new Option<string>.Some("0");
            var text = new Option<string>.Some("unknown");
            var module = new WmiMemoryModule(17179869184, zero, text, None);
            IReadOnlyList<WmiMemoryModule> modules = [module];
            var expected = new MachineRam { TotalGb = 16.0 };

            var ram = WmiHardware.ParseRam(modules).OrThrow();
            Assert.Equal(expected, ram);
        }

        [Fact]
        public void WithoutAModule_Fails()
        {
            var ram = WmiHardware.ParseRam([]);
            Assert.IsType<Result<MachineRam, string>.Failure>(ram);
        }
    }

    public sealed class ToMachineDisks
    {
        [Fact]
        public void SeveralDrives_ListsTheLargeOnesThatAreNotVirtualWithTheirTypeFromTheMediaType()
        {
            var model = new Option<string>.Some("Samsung SSD 870 EVO 1TB      ");
            var fixedMedia = new Option<string>.Some("Fixed hard disk media");
            var removable = new Option<string>.Some("Removable Media");
            var large = new WmiDiskDrive(model, 1000202273280, fixedMedia);
            var small = new WmiDiskDrive(model, 64023257088, removable);
            var unnamed = new WmiDiskDrive(None, 2000396321280, None);
            var virtualModel = new Option<string>.Some("Microsoft Virtual Disk");
            var virtualDisk = new WmiDiskDrive(virtualModel, 1099511627776, fixedMedia);
            IReadOnlyList<WmiDiskDrive> drives = [large, small, unnamed, virtualDisk];
            MachineDisk[] expected =
            [
                new() { Name = "Samsung SSD 870 EVO 1TB", Size = "931.5G", Type = "HDD", Model = "Samsung SSD 870 EVO 1TB" },
                new() { Name = "Unknown Disk", Size = "1.9T", Type = "Unknown" },
            ];

            var disks = WmiHardware.ToMachineDisks(drives);
            Assert.Equal(expected, disks);
        }
    }
}
