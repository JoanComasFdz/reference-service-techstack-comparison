using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;
using PerformanceTester.Reporting.Commands;
using PerformanceTester.Reporting.Hardware;

namespace PerformanceTester.Reporting.Mac;

/// <summary>
/// Detects a Mac: runs <c>sw_vers</c> for the release and <c>sysctl</c> for the CPU and the RAM. The disks aren't
/// listed: macOS has no command that gives a whole disk's size and type in a stable text form. Shell code: the pure
/// parsers decide what the output says.
/// </summary>
internal sealed class MacSystemInfoDetector : ISystemInfoDetector
{
    private const string Os = "macOS";

    private readonly CommandRunner _commands;
    private readonly ILogger<MacSystemInfoDetector> _logger;
    private readonly Lazy<Task<SystemInfo>> _detection;

    public MacSystemInfoDetector(CommandRunner commands, ILogger<MacSystemInfoDetector> logger)
    {
        _commands = commands;
        _logger = logger;
        _detection = new Lazy<Task<SystemInfo>>(DetectAsync);
    }

    /// <inheritdoc />
    public Task<SystemInfo> GetSystemInfoAsync() => _detection.Value;

    private async Task<SystemInfo> DetectAsync()
    {
        var swVers = await _commands.RunAsync(SwVers.FileName, SwVers.Arguments, SwVers.Timeout);
        var sysctl = await _commands.RunAsync(Sysctl.FileName, Sysctl.Arguments, Sysctl.Timeout);
        var logicalProcessors = Environment.ProcessorCount;
        var kernelVersion = Environment.OSVersion.Version.ToString();
        var release = from output in swVers
                      from name in SwVers.Release(output)
                      select name;
        var cpu = sysctl.Select(output => Sysctl.Cpu(output, logicalProcessors));
        var ram = from output in sysctl
                  from detected in Sysctl.Ram(output)
                  select detected;
        var undetectedCpu = Undetected.Cpu(logicalProcessors);
        var osRelease = OrUndetected(release, "macOS release", kernelVersion);
        var cpuInfo = OrUndetected(cpu, "CPU", undetectedCpu);
        var ramInfo = OrUndetected(ram, "RAM", Undetected.Ram);
        return new SystemInfo
        {
            Os = Os,
            OsRelease = osRelease,
            OsVersion = Environment.OSVersion.VersionString,
            Cpu = cpuInfo,
            Ram = ramInfo,
            Disks = [],
        };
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
