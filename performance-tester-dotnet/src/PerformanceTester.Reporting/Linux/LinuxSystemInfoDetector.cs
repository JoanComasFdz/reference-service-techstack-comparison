using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;
using PerformanceTester.Reporting.Commands;
using PerformanceTester.Reporting.Hardware;
using PerformanceTester.Reporting.Windows;

namespace PerformanceTester.Reporting.Linux;

/// <summary>
/// Detects a Linux machine: reads <c>/etc/os-release</c>, <c>/proc/version</c>, <c>/proc/cpuinfo</c> and
/// <c>/proc/meminfo</c>, and runs <c>lsblk</c>. Under WSL2 the RAM and the disks are the Windows host's, asked of
/// PowerShell, because WSL only sees its virtual machine's; when PowerShell can't tell, they come from
/// <c>/proc/meminfo</c> and <c>lsblk</c> as on Linux. Shell code: the pure parsers decide what the text says.
/// </summary>
internal sealed class LinuxSystemInfoDetector : ISystemInfoDetector
{
    private const string Os = "Linux";

    private readonly CommandRunner _commands;
    private readonly ILogger<LinuxSystemInfoDetector> _logger;
    private readonly Lazy<Task<SystemInfo>> _detection;

    public LinuxSystemInfoDetector(CommandRunner commands, ILogger<LinuxSystemInfoDetector> logger)
    {
        _commands = commands;
        _logger = logger;
        _detection = new Lazy<Task<SystemInfo>>(DetectAsync);
    }

    /// <inheritdoc />
    public Task<SystemInfo> GetSystemInfoAsync() => _detection.Value;

    /// <summary>
    /// Reads the files, decides from them (the WSL version among the rest), then asks the commands that WSL2 or Linux
    /// needs.
    /// </summary>
    private async Task<SystemInfo> DetectAsync()
    {
        var osRelease = await ReadAsync(OsRelease.Path);
        var procVersion = await ReadAsync(WslKernel.Path);
        var cpuinfo = await ReadAsync(ProcCpuinfo.Path);
        var meminfo = await ReadAsync(ProcMeminfo.Path);
        var runWslExists = Directory.Exists(WslKernel.RunWslPath);
        var logicalProcessors = Environment.ProcessorCount;
        var kernelVersion = Environment.OSVersion.Version.ToString();
        var wslVersion = procVersion.Match(
            read => WslKernel.Version(read.Value, runWslExists),
            unreadable => new Option<string>.None());
        var distroName = osRelease.Match(
            read => OsRelease.DistroName(read.Value),
            unreadable => new Option<string>.None());
        var cpu = cpuinfo.Select(text => ProcCpuinfo.Parse(text, logicalProcessors));
        var fromProc = from text in meminfo
                       from ram in ProcMeminfo.Parse(text)
                       select ram;
        var onWsl2 = WslKernel.IsWsl2(wslVersion);
        var ramInfo = await RamAsync(onWsl2, fromProc);
        var disks = await DisksAsync(onWsl2);
        var release = distroName.Match(some => some.Value, none => kernelVersion);
        var wsl = wslVersion.Match<string?>(some => some.Value, none => null);
        var undetectedCpu = Undetected.Cpu(logicalProcessors);
        var cpuInfo = OrUndetected(cpu, "CPU", undetectedCpu);
        return new SystemInfo
        {
            Os = Os,
            OsRelease = release,
            OsVersion = Environment.OSVersion.VersionString,
            WslVersion = wsl,
            Cpu = cpuInfo,
            Ram = ramInfo,
            Disks = disks,
        };
    }

    /// <summary>The Windows host's RAM under WSL2, or what <c>/proc/meminfo</c> says.</summary>
    private async Task<RamInfo> RamAsync(bool onWsl2, Result<RamInfo, string> fromProc)
    {
        if (!onWsl2)
        {
            return OrUndetected(fromProc, "RAM", Undetected.Ram);
        }

        var query = await RunPowerShellAsync(PhysicalMemory.Command);
        var fromHost = from output in query
                       from ram in PhysicalMemory.Parse(output)
                       select ram;
        return fromHost.Match(
            success => success.Value,
            failure => RamFromProc(failure.Error, fromProc));
    }

    private RamInfo RamFromProc(string hostFailure, Result<RamInfo, string> fromProc)
    {
        _logger.LogWarning("Couldn't read the Windows host's RAM, reading WSL's instead: {Reason}", hostFailure);
        return OrUndetected(fromProc, "RAM", Undetected.Ram);
    }

    /// <summary>The Windows host's disks under WSL2, or what <c>lsblk</c> lists.</summary>
    private async Task<IReadOnlyList<DiskInfo>> DisksAsync(bool onWsl2)
    {
        if (!onWsl2)
        {
            return await DisksFromLsblkAsync();
        }

        var query = await RunPowerShellAsync(PhysicalDisks.Command);
        var fromHost = from output in query
                       from disks in PhysicalDisks.Parse(output)
                       select disks;
        var listed = fromHost.Ensure(disks => disks.Count > 0, disks => "no disk is large enough and not virtual");
        return await listed.Match(
            success => Task.FromResult(success.Value),
            failure => DisksFromLsblkAsync(failure.Error));
    }

    private Task<IReadOnlyList<DiskInfo>> DisksFromLsblkAsync(string hostFailure)
    {
        _logger.LogWarning("Couldn't read the Windows host's disks, listing WSL's instead: {Reason}", hostFailure);
        return DisksFromLsblkAsync();
    }

    private async Task<IReadOnlyList<DiskInfo>> DisksFromLsblkAsync()
    {
        var listed = await _commands.RunAsync(Lsblk.FileName, Lsblk.Arguments, Lsblk.Timeout);
        var disks = listed.Select(Lsblk.Disks);
        return OrUndetected(disks, "disks", []);
    }

    private Task<Result<string, string>> RunPowerShellAsync(string command)
    {
        var arguments = PowerShell.Arguments(command);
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
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new Result<string, string>.Failure($"Couldn't read {path}: {ex.Message}");
        }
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
}
