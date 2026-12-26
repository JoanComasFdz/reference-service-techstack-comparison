using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Text;
using PerformanceTester.SystemMonitoring.Hardware;

namespace PerformanceTester.SystemMonitoring.Windows;

/// <summary>
/// The CPU, RAM and disks from what WMI says about them on Windows.
/// </summary>
internal static class WmiHardware
{
    /// <summary>
    /// The processor's model (cleaned of control characters), its cores as the physical processors (1 when not a number), and its maximum
    /// speed (none unless more than 0). Without a processor, the CPU is undetected.
    /// </summary>
    /// <param name="processor">The first <c>Win32_Processor</c>, if WMI listed one.</param>
    /// <param name="logicalProcessors">The logical processors the runtime sees.</param>
    public static MachineCpu ToMachineCpu(Option<WmiProcessor> processor, int logicalProcessors) =>
        processor.Match(
            some => ToMachineCpu(some.Value, logicalProcessors),
            none => Undetected.BuildCpu(logicalProcessors));

    /// <summary>
    /// The RAM the modules make (<see cref="MemoryModules.ToMachineRam"/>), their speed and type read from WMI's text
    /// (0, unknown, when it isn't a number). Fails without a module.
    /// </summary>
    public static Result<MachineRam, string> ParseRam(IReadOnlyList<WmiMemoryModule> modules)
    {
        var read = modules.Select(ToMemoryModule).ToList();
        return MemoryModules.ToMachineRam(read, "WMI");
    }

    /// <summary>
    /// Each drive of at least <see cref="DiskSize.MinimumGb"/> that isn't virtual (<see cref="VirtualDisks"/>), named
    /// after its model (cleaned of control characters; <see cref="Undetected.DiskName"/> without one), its type from
    /// WMI's media type.
    /// </summary>
    public static IReadOnlyList<MachineDisk> ToMachineDisks(IReadOnlyList<WmiDiskDrive> drives) =>
        drives
            .Where(drive => DiskSize.IsListed(drive.Bytes))
            .Select(ToDiskInfo)
            .Where(disk => !VirtualDisks.IsVirtual(disk.Name))
            .ToList();

    private static MachineCpu ToMachineCpu(WmiProcessor processor, int logicalProcessors)
    {
        var model = processor.Name.ValueOr(Undetected.CpuModel);
        var cores = processor.NumberOfCores.Match(some => ParseWhole(some.Value, 1), none => 1);
        var speed = processor.MaxClockSpeed.Match(some => ParseWhole(some.Value, 0), none => 0);
        return new MachineCpu
        {
            Model = ControlCharacters.Clean(model),
            LogicalProcessors = logicalProcessors,
            PhysicalProcessors = cores,
            SpeedMhz = speed > 0 ? new Option<double>.Some(speed) : new Option<double>.None(),
        };
    }

    private static MemoryModule ToMemoryModule(WmiMemoryModule module)
    {
        var speed = module.Speed.Match(some => ParseLong(some.Value), none => 0L);
        var type = module.SmbiosMemoryType.Match(some => ParseLong(some.Value), none => 0L);
        return new MemoryModule(module.Bytes, speed, type, module.Manufacturer);
    }

    private static int ParseWhole(string text, int otherwise)
    {
        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : otherwise;
    }

    // 0, unknown, when it isn't a number.
    private static long ParseLong(string text)
    {
        return long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : 0;
    }

    private static MachineDisk ToDiskInfo(WmiDiskDrive drive)
    {
        var model = drive.Model.Select(ControlCharacters.Clean);
        var mediaType = drive.MediaType.ValueOr(string.Empty);
        return new MachineDisk
        {
            Name = model.ValueOr(Undetected.DiskName),
            Size = DiskSize.Format(drive.Bytes),
            Type = DiskType.FromWmiMediaType(mediaType),
            Model = model,
        };
    }
}
