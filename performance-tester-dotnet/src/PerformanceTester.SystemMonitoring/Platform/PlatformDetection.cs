using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Commands;
using PerformanceTester.Infrastructure.Files;

namespace PerformanceTester.SystemMonitoring.Platform;

/// <summary>
/// Works out, once at startup, where the tester runs and so where the system's metrics come from: <c>/proc</c> in a
/// container (which measures the container) and on Linux; the Windows host through PowerShell on Windows, and from WSL2
/// when PowerShell can be run there. Reads files and runs PowerShell: shell code, called by
/// <c>AddSystemMonitoring</c>.
/// </summary>
internal static class PlatformDetection
{
    private static readonly string[] PowerShellOnPath = ["powershell.exe", "pwsh"];

    private static readonly string[] PowerShellPaths =
    [
        "/mnt/c/Windows/System32/WindowsPowerShell/v1.0/powershell.exe", // WSL2
        "/mnt/c/Windows/SysWOW64/WindowsPowerShell/v1.0/powershell.exe", // WSL2, 32-bit
        "C:\\Windows\\System32\\WindowsPowerShell\\v1.0\\powershell.exe", // Windows
    ];

    private static readonly TimeSpan PowerShellTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Detects the platform and chooses the source, running PowerShell with <paramref name="commands"/>.</summary>
    public static DetectedPlatform Detect(CommandRunner commands)
    {
        var wslVersion = DetectWslVersion();
        var source = DetectSource(wslVersion, commands);
        return new DetectedPlatform(source, wslVersion);
    }

    /// <summary>
    /// <c>/proc</c> in a container and on Linux or WSL1; the Windows host, through PowerShell, on Windows and under WSL2
    /// when PowerShell is found.
    /// </summary>
    private static SystemSource DetectSource(Option<string> wslVersion, CommandRunner commands)
    {
        if (IsContainer())
        {
            return new SystemSource.Proc();
        }

        if (OperatingSystem.IsWindows())
        {
            // Without a working PowerShell, the queries fail at the first sample, with the reason.
            var powerShell = FindPowerShell(commands).ValueOr("powershell.exe");
            return new SystemSource.WindowsHost(powerShell);
        }

        var isWsl2 = WslKernel.IsWsl2(wslVersion);
        return isWsl2
            ? FindPowerShell(commands).Match<SystemSource>(
                found => new SystemSource.WindowsHost(found.Value),
                none => new SystemSource.Proc())
            : new SystemSource.Proc();
    }

    /// <summary>"WSL1" or "WSL2" from <c>/proc/version</c> and <c>/run/WSL</c>; none outside WSL.</summary>
    private static Option<string> DetectWslVersion()
    {
        var procVersion = ReadIfPresent(WslKernel.Path);
        var runWslExists = Directory.Exists(WslKernel.RunWslPath);
        return procVersion.Match(
            found => WslKernel.ReadVersion(found.Value, runWslExists),
            none => new Option<string>.None());
    }

    /// <summary>
    /// Docker's marker file, the dev container's variable, or a container runtime in PID 1's cgroup.
    /// </summary>
    private static bool IsContainer()
    {
        if (File.Exists("/.dockerenv"))
        {
            return true;
        }

        var devContainer = Environment.GetEnvironmentVariable("DEVCONTAINER");
        if (string.Equals(devContainer, "true", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var cgroup = ReadIfPresent("/proc/1/cgroup");
        return cgroup.Match(
            found => PlatformSignals.IsContainerCgroup(found.Value),
            none => false);
    }

    private static Option<string> ReadIfPresent(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return new Option<string>.None();
            }

            var text = File.ReadAllText(path);
            return new Option<string>.Some(text);
        }
        catch (Exception ex) when (FileErrors.IsExpected(ex))
        {
            return new Option<string>.None();
        }
    }

    /// <summary>
    /// The first PowerShell that runs: on the PATH, then at the usual Windows paths (seen from WSL2 or Windows).
    /// </summary>
    private static Option<string> FindPowerShell(CommandRunner commands)
    {
        var installed = PowerShellPaths.Where(File.Exists);
        var candidates = PowerShellOnPath.Concat(installed);
        var working = candidates.FirstOrDefault(candidate => CanRun(candidate, commands));
        return working is null ? new Option<string>.None() : new Option<string>.Some(working);
    }

    /// <summary>
    /// Whether <paramref name="powerShell"/> starts and exits cleanly within 5 s. Waits for it: the platform is
    /// detected once, while the services are registered, before anything else runs.
    /// </summary>
    private static bool CanRun(string powerShell, CommandRunner commands)
    {
        var run = commands.RunAsync(powerShell, "-NoProfile -Command \"exit 0\"", PowerShellTimeout).GetAwaiter().GetResult();
        return run.Match(succeeded => true, failed => false);
    }
}
