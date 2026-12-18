#if WINDOWS
using System.Management;
using System.Runtime.InteropServices;
#endif
using System.Runtime.Versioning;
using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;
using PerformanceTester.Reporting.Commands;
using PerformanceTester.Reporting.Hardware;

namespace PerformanceTester.Reporting.Windows;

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
internal sealed class WindowsSystemInfoDetector : ISystemInfoDetector
{
    private const string Os = "Windows";

    private readonly CommandRunner _commands;
    private readonly ILogger<WindowsSystemInfoDetector> _logger;
    private readonly Lazy<Task<SystemInfo>> _detection;

    public WindowsSystemInfoDetector(CommandRunner commands, ILogger<WindowsSystemInfoDetector> logger)
    {
        _commands = commands;
        _logger = logger;
        _detection = new Lazy<Task<SystemInfo>>(DetectAsync);
    }

    /// <inheritdoc />
    public Task<SystemInfo> GetSystemInfoAsync() => _detection.Value;

    /// <summary>Asks WMI and PowerShell, then decides from their answers.</summary>
    private async Task<SystemInfo> DetectAsync()
    {
        var processor = await ReadProcessorAsync();
        var modules = await ReadMemoryModulesAsync();
        var arguments = PowerShell.Arguments(PhysicalDisks.Command);
        var diskQuery = await _commands.RunAsync(PowerShell.FileName, arguments, PowerShell.Timeout);
        var logicalProcessors = Environment.ProcessorCount;
        var cpu = processor.Select(found => WmiHardware.Cpu(found, logicalProcessors));
        var ram = from read in modules
                  from described in WmiHardware.Ram(read)
                  select described;
        var fromPowerShell = from output in diskQuery
                             from listed in PhysicalDisks.Parse(output)
                             select listed;
        var disks = await fromPowerShell.Match(
            success => Task.FromResult(success.Value),
            failure => DisksFromWmiAsync(failure.Error));
        var release = Environment.OSVersion.Version.ToString();
        var undetectedCpu = Undetected.Cpu(logicalProcessors);
        var cpuInfo = OrUndetected(cpu, "CPU", undetectedCpu);
        var ramInfo = OrUndetected(ram, "RAM", Undetected.Ram);
        return new SystemInfo
        {
            Os = Os,
            OsRelease = release,
            OsVersion = Environment.OSVersion.VersionString,
            WslVersion = null,
            Cpu = cpuInfo,
            Ram = ramInfo,
            Disks = disks,
        };
    }

    private async Task<IReadOnlyList<DiskInfo>> DisksFromWmiAsync(string powerShellFailure)
    {
        _logger.LogWarning("Couldn't list the disks with PowerShell, asking WMI instead: {Reason}", powerShellFailure);
        var drives = await ReadDiskDrivesAsync();
        var disks = drives.Select(WmiHardware.Disks);
        return OrUndetected(disks, "disks", []);
    }

    private T OrUndetected<T>(Result<T, string> detected, string part, T undetected) =>
        detected.Match(
            success => success.Value,
            failure => LogUndetected(part, failure.Error, undetected));

    private T LogUndetected<T>(string part, string reason, T undetected)
    {
        _logger.LogWarning("Couldn't detect the machine's {Part}, the report leaves it unknown: {Reason}", part, reason);
        return undetected;
    }

#if WINDOWS
    /// <summary>The first <c>Win32_Processor</c>; none when WMI lists none.</summary>
    private static Task<Result<Option<WmiProcessor>, string>> ReadProcessorAsync() =>
        QueryWmiAsync("SELECT * FROM Win32_Processor", FirstProcessor);

    private static Task<Result<IReadOnlyList<WmiMemoryModule>, string>> ReadMemoryModulesAsync() =>
        QueryWmiAsync("SELECT * FROM Win32_PhysicalMemory", MemoryModules);

    private static Task<Result<IReadOnlyList<WmiDiskDrive>, string>> ReadDiskDrivesAsync() =>
        QueryWmiAsync("SELECT * FROM Win32_DiskDrive", DiskDrives);

    private static Option<WmiProcessor> FirstProcessor(IReadOnlyList<ManagementBaseObject> processors)
    {
        if (processors.Count == 0)
        {
            return new Option<WmiProcessor>.None();
        }

        var first = processors[0];
        var name = Text(first, "Name");
        var cores = Text(first, "NumberOfCores");
        var speed = Text(first, "MaxClockSpeed");
        var processor = new WmiProcessor(name, cores, speed);
        return new Option<WmiProcessor>.Some(processor);
    }

    private static IReadOnlyList<WmiMemoryModule> MemoryModules(IReadOnlyList<ManagementBaseObject> modules) =>
        modules.Select(MemoryModule).ToList();

    private static WmiMemoryModule MemoryModule(ManagementBaseObject module)
    {
        var bytes = Bytes(module, "Capacity");
        var speed = Text(module, "Speed");
        var type = Text(module, "SMBIOSMemoryType");
        var manufacturer = Text(module, "Manufacturer");
        return new WmiMemoryModule(bytes, speed, type, manufacturer);
    }

    private static IReadOnlyList<WmiDiskDrive> DiskDrives(IReadOnlyList<ManagementBaseObject> drives) =>
        drives.Select(DiskDrive).ToList();

    private static WmiDiskDrive DiskDrive(ManagementBaseObject drive)
    {
        var model = Text(drive, "Model");
        var bytes = Bytes(drive, "Size");
        var mediaType = Text(drive, "MediaType");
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

    private static Option<string> Text(ManagementBaseObject item, string property) =>
        item[property] is { } value
            ? Some(value)
            : new Option<string>.None();

    private static Option<string> Some(object value)
    {
        var text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        return new Option<string>.Some(text);
    }

    private static long Bytes(ManagementBaseObject item, string property) =>
        Convert.ToInt64(item[property] ?? 0L, CultureInfo.InvariantCulture);
#else
    private static Task<Result<Option<WmiProcessor>, string>> ReadProcessorAsync() => NotBuiltOnWindowsAsync<Option<WmiProcessor>>();

    private static Task<Result<IReadOnlyList<WmiMemoryModule>, string>> ReadMemoryModulesAsync() => NotBuiltOnWindowsAsync<IReadOnlyList<WmiMemoryModule>>();

    private static Task<Result<IReadOnlyList<WmiDiskDrive>, string>> ReadDiskDrivesAsync() => NotBuiltOnWindowsAsync<IReadOnlyList<WmiDiskDrive>>();

    private static Task<Result<T, string>> NotBuiltOnWindowsAsync<T>()
    {
        Result<T, string> failure = new Result<T, string>.Failure("WMI isn't available: this build wasn't made on Windows");
        return Task.FromResult(failure);
    }
#endif
}
