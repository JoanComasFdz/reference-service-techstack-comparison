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
    /// The total of the modules' capacities in GB (GiB), rounded to two decimals, and the first module's speed
    /// ("4800 MHz", as WMI gives it), type (when its code is known) and manufacturer (cleaned of control characters).
    /// Fails without a module.
    /// </summary>
    public static Result<MachineRam, string> ParseRam(IReadOnlyList<WmiMemoryModule> modules)
    {
        if (modules.Count == 0)
        {
            return new Result<MachineRam, string>.Failure("WMI listed no memory module");
        }

        var first = modules[0];
        var totalGb = modules.Sum(module => module.Bytes) / 1024.0 / 1024.0 / 1024.0;
        var type = first.SmbiosMemoryType.Match(
            some => long.TryParse(some.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var code)
                ? MemoryType.FromSmbios(code)
                : new Option<string>.None(),
            none => new Option<string>.None());
        var ram = new MachineRam
        {
            TotalGb = Math.Round(totalGb, 2),
            Speed = first.Speed.Match<string?>(some => $"{some.Value} MHz", none => null),
            Type = type.Match<string?>(some => some.Value, none => null),
            Manufacturer = first.Manufacturer.Match<string?>(some => ControlCharacters.Clean(some.Value), none => null),
        };
        return new Result<MachineRam, string>.Success(ram);
    }

    /// <summary>
    /// Each drive of at least <see cref="DiskSize.MinimumGb"/>, named after its model (cleaned of control characters;
    /// "Unknown Disk" without one), its type from WMI's media type.
    /// </summary>
    public static IReadOnlyList<MachineDisk> ToMachineDisks(IReadOnlyList<WmiDiskDrive> drives) =>
        drives
            .Where(drive => DiskSize.IsListed(drive.Bytes))
            .Select(ToDiskInfo)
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
            SpeedMhz = speed > 0 ? speed : null,
        };
    }

    private static int ParseWhole(string text, int otherwise)
    {
        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : otherwise;
    }

    private static MachineDisk ToDiskInfo(WmiDiskDrive drive)
    {
        var model = drive.Model.Match<string?>(some => ControlCharacters.Clean(some.Value), none => null);
        var mediaType = drive.MediaType.ValueOr(string.Empty);
        return new MachineDisk
        {
            Name = model ?? "Unknown Disk",
            Size = DiskSize.Format(drive.Bytes),
            Type = DiskType.FromWmiMediaType(mediaType),
            Model = model,
        };
    }
}
