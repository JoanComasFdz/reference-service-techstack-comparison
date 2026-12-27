#if WINDOWS
using System.Management;
using System.Runtime.InteropServices;
#endif
using System.Runtime.Versioning;
using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Commands;
using PerformanceTester.SystemMonitoring.Hardware;

namespace PerformanceTester.SystemMonitoring.Windows;

/// <summary>
/// Detects a Windows machine: the CPU and RAM from WMI (<c>Win32_Processor</c>, <c>Win32_PhysicalMemory</c>), the
/// disks from PowerShell's <c>Get-PhysicalDisk</c>, which tells SSDs, HDDs and the bus apart, or from WMI's
/// <c>Win32_DiskDrive</c> when PowerShell can't tell. Shell code: the pure functions decide what the answers say.
/// </summary>
/// <remarks>
/// WMI (<c>System.Management</c>) is only referenced when the project is built on Windows (the <c>WINDOWS</c>
/// symbol). Built elsewhere, the CPU and RAM are unknown and the disks come from PowerShell alone.
/// </remarks>
[SupportedOSPlatform("windows")]
internal sealed partial class WindowsMachineDetector : IMachineDetector
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "Couldn't list the disks with PowerShell, asking WMI instead: {Reason}")]
    private partial void LogPowerShellDisksUnread(string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Couldn't detect the Windows machine's {Part}, the report leaves it unknown: {Reason}")]
    private partial void LogPartUndetected(string part, string reason);

    private const string Os = "Windows";

    private readonly CommandRunner _commands;
    private readonly ILogger<WindowsMachineDetector> _logger;
    private readonly Lazy<Task<Machine>> _detection;

    public WindowsMachineDetector(CommandRunner commands, ILogger<WindowsMachineDetector> logger)
    {
        _commands = commands;
        _logger = logger;
        _detection = new Lazy<Task<Machine>>(DetectAsync);
    }

    /// <inheritdoc />
    public Task<Machine> GetMachineAsync() => _detection.Value;

    /// <summary>Asks WMI and PowerShell, then decides from their answers.</summary>
    private async Task<Machine> DetectAsync()
    {
        var processor = await ReadProcessorAsync();
        var modules = await ReadMemoryModulesAsync();
        var arguments = PowerShell.FormatArguments(PhysicalDisks.Command);
        var diskQuery = await _commands.RunAsync(PowerShell.FileName, arguments, PowerShell.Timeout);
        var logicalProcessors = Environment.ProcessorCount;
        var cpu = processor.Select(found => WmiHardware.ToMachineCpu(found, logicalProcessors));
        var ram = from read in modules
                  from described in WmiHardware.ParseRam(read)
                  select (Option<MachineRam>)new Option<MachineRam>.Some(described);
        var fromPowerShell = from output in diskQuery
                             from listed in PhysicalDisks.Parse(output)
                             select listed;
        var disks = await fromPowerShell.Match(
            success => Task.FromResult(success.Value),
            failure => ReadDisksFromWmiAsync(failure.Error));
        var release = Environment.OSVersion.Version.ToString();
        var undetectedCpu = Undetected.BuildCpu(logicalProcessors);
        var cpuInfo = ValueOrUndetected(cpu, "CPU", undetectedCpu);
        var ramInfo = ValueOrUndetected(ram, "RAM", Undetected.Ram);
        return new Machine
        {
            Os = Os,
            OsRelease = release,
            OsVersion = Environment.OSVersion.VersionString,
            Cpu = cpuInfo,
            Ram = ramInfo,
            RamSource = HardwareSource.ThisMachine,
            Disks = disks,
            DisksSource = HardwareSource.ThisMachine,
        };
    }

    private async Task<IReadOnlyList<MachineDisk>> ReadDisksFromWmiAsync(string powerShellFailure)
    {
        LogPowerShellDisksUnread(powerShellFailure);
        var drives = await ReadDiskDrivesAsync();
        var disks = drives.Select(WmiHardware.ToMachineDisks);
        return ValueOrUndetected(disks, "disks", []);
    }

    private T ValueOrUndetected<T>(Result<T, string> detected, string part, T undetected) =>
        detected.ValueOr(error =>
        {
            LogPartUndetected(part, error);
            return undetected;
        });

#if WINDOWS
    /// <summary>The first <c>Win32_Processor</c>; none when WMI lists none.</summary>
    private static Task<Result<Option<WmiProcessor>, string>> ReadProcessorAsync() =>
        QueryWmiAsync("SELECT * FROM Win32_Processor", ReadFirstProcessor);

    private static Task<Result<IReadOnlyList<WmiMemoryModule>, string>> ReadMemoryModulesAsync() =>
        QueryWmiAsync("SELECT * FROM Win32_PhysicalMemory", ReadMemoryModules);

    private static Task<Result<IReadOnlyList<WmiDiskDrive>, string>> ReadDiskDrivesAsync() =>
        QueryWmiAsync("SELECT * FROM Win32_DiskDrive", ReadDiskDrives);

    private static Option<WmiProcessor> ReadFirstProcessor(IReadOnlyList<ManagementBaseObject> processors)
    {
        if (processors.Count == 0)
        {
            return new Option<WmiProcessor>.None();
        }

        var first = processors[0];
        var name = ReadText(first, "Name");
        var cores = ReadText(first, "NumberOfCores");
        var speed = ReadText(first, "MaxClockSpeed");
        var processor = new WmiProcessor(name, cores, speed);
        return new Option<WmiProcessor>.Some(processor);
    }

    private static IReadOnlyList<WmiMemoryModule> ReadMemoryModules(IReadOnlyList<ManagementBaseObject> modules) =>
        modules.Select(ReadMemoryModule).ToList();

    private static WmiMemoryModule ReadMemoryModule(ManagementBaseObject module)
    {
        var bytes = ReadBytes(module, "Capacity");
        var speed = ReadText(module, "Speed");
        var type = ReadText(module, "SMBIOSMemoryType");
        var manufacturer = ReadText(module, "Manufacturer");
        return new WmiMemoryModule(bytes, speed, type, manufacturer);
    }

    private static IReadOnlyList<WmiDiskDrive> ReadDiskDrives(IReadOnlyList<ManagementBaseObject> drives) =>
        drives.Select(ReadDiskDrive).ToList();

    private static WmiDiskDrive ReadDiskDrive(ManagementBaseObject drive)
    {
        var model = ReadText(drive, "Model");
        var bytes = ReadBytes(drive, "Size");
        var mediaType = ReadText(drive, "MediaType");
        return new WmiDiskDrive(model, bytes, mediaType);
    }

    /// <summary>
    /// Runs <paramref name="query"/> on the thread pool (WMI only answers synchronously) and reads its objects with
    /// <paramref name="read"/>, while they can be read.
    /// </summary>
    /// <returns>What <paramref name="read"/> made of them; a failure, with the reason, when WMI can't answer.</returns>
    private static Task<Result<T, string>> QueryWmiAsync<T>(string query, Func<IReadOnlyList<ManagementBaseObject>, T> read) =>
        Task.Run<Result<T, string>>(() =>
        {
            try
            {
                using var searcher = new ManagementObjectSearcher(query);
                using var results = searcher.Get();
                var objects = results.Cast<ManagementBaseObject>().ToList();
                var value = read(objects);
                return new Result<T, string>.Success(value);
            }
            catch (Exception ex) when (ex is ManagementException or COMException or UnauthorizedAccessException)
            {
                return new Result<T, string>.Failure($"WMI couldn't answer '{query}': {ex.Message}");
            }
        });

    private static Option<string> ReadText(ManagementBaseObject item, string property) =>
        item[property] is { } value
            ? ToSomeText(value)
            : new Option<string>.None();

    private static Option<string> ToSomeText(object value)
    {
        var text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        return new Option<string>.Some(text);
    }

    private static long ReadBytes(ManagementBaseObject item, string property) =>
        Convert.ToInt64(item[property] ?? 0L, CultureInfo.InvariantCulture);
#else
    private static Task<Result<Option<WmiProcessor>, string>> ReadProcessorAsync() => FailNotBuiltOnWindowsAsync<Option<WmiProcessor>>();

    private static Task<Result<IReadOnlyList<WmiMemoryModule>, string>> ReadMemoryModulesAsync() => FailNotBuiltOnWindowsAsync<IReadOnlyList<WmiMemoryModule>>();

    private static Task<Result<IReadOnlyList<WmiDiskDrive>, string>> ReadDiskDrivesAsync() => FailNotBuiltOnWindowsAsync<IReadOnlyList<WmiDiskDrive>>();

    private static Task<Result<T, string>> FailNotBuiltOnWindowsAsync<T>()
    {
        Result<T, string> failure = new Result<T, string>.Failure("WMI isn't available: this build wasn't made on Windows");
        return Task.FromResult(failure);
    }
#endif
}
