using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Commands;
using PerformanceTester.Infrastructure.Files;
using PerformanceTester.SystemMonitoring.Hardware;
using PerformanceTester.SystemMonitoring.Platform;
using PerformanceTester.SystemMonitoring.Reading;
using PerformanceTester.SystemMonitoring.Windows;

namespace PerformanceTester.SystemMonitoring.Linux;

/// <summary>
/// Detects a Linux machine: reads <c>/etc/os-release</c>, <c>/proc/cpuinfo</c> and <c>/proc/meminfo</c>, and runs
/// <c>lsblk</c>. The WSL version is the one <see cref="PlatformDetection"/> found. Under WSL2 the RAM and the disks are the Windows host's, asked of
/// PowerShell, because WSL only sees its virtual machine's; when PowerShell can't tell, they come from
/// <c>/proc/meminfo</c> and <c>lsblk</c> as on Linux. Shell code: the pure parsers decide what the text says.
/// </summary>
internal sealed partial class LinuxMachineDetector : IMachineDetector
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "Couldn't read the Windows host's RAM, reading WSL's instead: {Reason}")]
    private partial void LogHostRamUnread(string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Couldn't read the Windows host's disks, listing WSL's instead: {Reason}")]
    private partial void LogHostDisksUnread(string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Couldn't detect the Linux machine's {Part}, the report leaves it unknown: {Reason}")]
    private partial void LogPartUndetected(string part, string reason);

    private const string Os = "Linux";

    private readonly Option<string> _wslVersion;
    private readonly CommandRunner _commands;
    private readonly ILogger<LinuxMachineDetector> _logger;
    private readonly Lazy<Task<Machine>> _detection;

    public LinuxMachineDetector(Option<string> wslVersion, CommandRunner commands, ILogger<LinuxMachineDetector> logger)
    {
        _wslVersion = wslVersion;
        _commands = commands;
        _logger = logger;
        _detection = new Lazy<Task<Machine>>(DetectAsync);
    }

    /// <inheritdoc />
    public Task<Machine> GetMachineAsync() => _detection.Value;

    /// <summary>
    /// Reads the files, decides from them, then asks the commands that WSL2 or Linux needs.
    /// </summary>
    private async Task<Machine> DetectAsync()
    {
        var osRelease = await ReadAsync(OsRelease.Path);
        var cpuinfo = await ReadAsync(ProcCpuinfo.Path);
        var meminfo = await ReadAsync(ProcMeminfo.Path);
        var logicalProcessors = Environment.ProcessorCount;
        var kernelVersion = Environment.OSVersion.Version.ToString();
        var distroName = osRelease.Match(
            read => OsRelease.ReadDistroName(read.Value),
            unreadable => new Option<string>.None());
        var cpu = cpuinfo.Select(text => ProcCpuinfo.Parse(text, logicalProcessors));
        var fromProc = from text in meminfo
                       from ram in ProcMeminfo.ParseRam(text)
                       select ram;
        var onWsl2 = WslKernel.IsWsl2(_wslVersion);
        var ramInfo = onWsl2
            ? await ReadHostRamAsync(fromProc)
            : ValueOrUndetected(fromProc, "RAM", Undetected.Ram);
        var disks = onWsl2
            ? await ReadHostDisksAsync()
            : await ReadDisksFromLsblkAsync();
        var release = distroName.ValueOr(kernelVersion);
        var undetectedCpu = Undetected.BuildCpu(logicalProcessors);
        var cpuInfo = ValueOrUndetected(cpu, "CPU", undetectedCpu);
        return new Machine
        {
            Os = Os,
            OsRelease = release,
            OsVersion = Environment.OSVersion.VersionString,
            WslVersion = _wslVersion,
            Cpu = cpuInfo,
            Ram = ramInfo,
            Disks = disks,
        };
    }

    /// <summary>The Windows host's RAM under WSL2, or what <c>/proc/meminfo</c> says when PowerShell can't tell.</summary>
    private async Task<MachineRam> ReadHostRamAsync(Result<MachineRam, string> fromProc)
    {
        var query = await RunPowerShellAsync(PhysicalMemory.Command);
        var fromHost = from output in query
                       from ram in PhysicalMemory.Parse(output)
                       select ram;
        return fromHost.ValueOr(error => ReadRamFromProc(error, fromProc));
    }

    private MachineRam ReadRamFromProc(string hostFailure, Result<MachineRam, string> fromProc)
    {
        LogHostRamUnread(hostFailure);
        return ValueOrUndetected(fromProc, "RAM", Undetected.Ram);
    }

    /// <summary>The Windows host's disks under WSL2, or what <c>lsblk</c> lists when PowerShell can't tell.</summary>
    private async Task<IReadOnlyList<MachineDisk>> ReadHostDisksAsync()
    {
        var query = await RunPowerShellAsync(PhysicalDisks.Command);
        var fromHost = from output in query
                       from disks in PhysicalDisks.Parse(output)
                       select disks;
        var listed = fromHost.Ensure(disks => disks.Count > 0, disks => "no disk is large enough and not virtual");
        return await listed.Match(
            success => Task.FromResult(success.Value),
            failure => ReadDisksFromLsblkAsync(failure.Error));
    }

    private Task<IReadOnlyList<MachineDisk>> ReadDisksFromLsblkAsync(string hostFailure)
    {
        LogHostDisksUnread(hostFailure);
        return ReadDisksFromLsblkAsync();
    }

    private async Task<IReadOnlyList<MachineDisk>> ReadDisksFromLsblkAsync()
    {
        var listed = await _commands.RunAsync(Lsblk.FileName, Lsblk.Arguments, Lsblk.Timeout);
        var disks = listed.Select(Lsblk.ParseDisks);
        return ValueOrUndetected(disks, "disks", []);
    }

    private Task<Result<string, string>> RunPowerShellAsync(string command)
    {
        var arguments = PowerShell.FormatArguments(command);
        return _commands.RunAsync(PowerShell.FileName, arguments, PowerShell.Timeout);
    }

    /// <summary>The file's text, or why it couldn't be read (it doesn't exist, or isn't readable).</summary>
    private static async Task<Result<string, string>> ReadAsync(string path)
    {
        try
        {
            var text = await File.ReadAllTextAsync(path);
            return new Result<string, string>.Success(text);
        }
        catch (Exception ex) when (FileErrors.IsExpected(ex))
        {
            return new Result<string, string>.Failure($"Couldn't read {path}: {ex.Message}");
        }
    }

    private T ValueOrUndetected<T>(Result<T, string> detected, string part, T undetected) =>
        detected.ValueOr(error =>
        {
            LogPartUndetected(part, error);
            return undetected;
        });
}
