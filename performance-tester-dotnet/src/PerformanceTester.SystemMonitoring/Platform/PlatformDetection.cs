using System.ComponentModel;
using System.Diagnostics;
using PerformanceTester.Functional;

namespace PerformanceTester.SystemMonitoring.Platform;

/// <summary>
/// Works out, once at startup, where the tester runs and so where the system's metrics come from: <c>/proc</c> in a
/// container (which measures the container) and on Linux; the Mach host statistics on macOS; the Windows host through
/// PowerShell on Windows, and from WSL2 when PowerShell can be run there. Reads files and runs PowerShell: shell code, called by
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

    /// <summary>Detects the platform and chooses the source.</summary>
    public static DetectedPlatform Detect()
    {
        var isWsl2 = IsWsl2();
        var source = DetectSource(isWsl2);
        return new DetectedPlatform(source, isWsl2);
    }

    private static SystemSource DetectSource(bool isWsl2)
    {
        if (IsContainer())
        {
            return new SystemSource.Proc();
        }

        if (OperatingSystem.IsMacOS())
        {
            return new SystemSource.MacHost();
        }

        if (OperatingSystem.IsWindows())
        {
            // Without a working PowerShell, the queries fail at the first sample, with the reason.
            var powerShell = FindPowerShell().Match(found => found.Value, none => "powershell.exe");
            return new SystemSource.WindowsHost(powerShell);
        }

        return isWsl2
            ? FindPowerShell().Match<SystemSource>(
                found => new SystemSource.WindowsHost(found.Value),
                none => new SystemSource.Proc())
            : new SystemSource.Proc();
    }

    private static bool IsWsl2()
    {
        var procVersion = ReadIfPresent("/proc/version");
        return procVersion.Match(
            found => PlatformSignals.IsWsl2Kernel(found.Value),
            none => false);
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
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new Option<string>.None();
        }
    }

    /// <summary>
    /// The first PowerShell that runs: on the PATH, then at the usual Windows paths (seen from WSL2 or Windows).
    /// </summary>
    private static Option<string> FindPowerShell()
    {
        var installed = PowerShellPaths.Where(File.Exists);
        var candidates = PowerShellOnPath.Concat(installed);
        var working = candidates.FirstOrDefault(Runs);
        return working is null ? new Option<string>.None() : new Option<string>.Some(working);
    }

    private static bool Runs(string powerShell)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = powerShell,
            Arguments = "-NoProfile -Command \"exit 0\"",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        try
        {
            using var process = Process.Start(startInfo);
            if (process is null)
            {
                return false;
            }

            if (process.WaitForExit(TimeSpan.FromSeconds(5)))
            {
                return process.ExitCode == 0;
            }

            process.Kill(entireProcessTree: true);
            return false;
        }
        catch (Win32Exception)
        {
            // Not installed, or not executable here.
            return false;
        }
    }
}
