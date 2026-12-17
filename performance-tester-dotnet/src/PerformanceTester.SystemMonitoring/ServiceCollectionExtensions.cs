using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;
using PerformanceTester.SystemMonitoring.Platform;
using PerformanceTester.SystemMonitoring.ValueObjects;

namespace PerformanceTester.SystemMonitoring;

/// <summary>
/// Registers the SystemMonitoring slice.
/// </summary>
public static class ServiceCollectionExtensions
{
    private static readonly string[] PowerShellOnPath = ["powershell.exe", "pwsh"];

    private static readonly string[] PowerShellPaths =
    [
        "/mnt/c/Windows/System32/WindowsPowerShell/v1.0/powershell.exe", // WSL2
        "/mnt/c/Windows/SysWOW64/WindowsPowerShell/v1.0/powershell.exe", // WSL2, 32-bit
        "C:\\Windows\\System32\\WindowsPowerShell\\v1.0\\powershell.exe", // Windows
    ];

    /// <summary>
    /// Registers <see cref="SystemMonitor"/> as a singleton and as a hosted service. It starts with the host and waits
    /// for <see cref="SystemMonitor.StartMonitoringAsync"/>.
    /// </summary>
    /// <param name="services">Service collection.</param>
    /// <param name="samplingInterval">The time between samples; 500 ms when not given.</param>
    /// <returns>The service collection, for chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException">When <paramref name="samplingInterval"/> isn't positive.</exception>
    /// <remarks>
    /// Where the metrics come from is decided here, once: <c>/proc</c> in a container (which measures the container)
    /// and on Linux; the Windows host through PowerShell on Windows, and from WSL2 when PowerShell can be run there.
    /// </remarks>
    public static IServiceCollection AddSystemMonitoring(this IServiceCollection services, TimeSpan? samplingInterval = null)
    {
        var interval = samplingInterval is { } given
            ? SamplingInterval.Parse(given).Match(
                success => success.Value,
                failure => throw new ArgumentOutOfRangeException(nameof(samplingInterval), given, failure.Error))
            : SamplingInterval.Default;
        var isWsl2 = IsWsl2();
        var source = DetectSource(isWsl2);
        services.AddSingleton(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<SystemMonitor>>();
            return new SystemMonitor(source, isWsl2, interval, logger);
        });
        services.AddHostedService(sp => sp.GetRequiredService<SystemMonitor>());

        return services;
    }

    private static SystemSource DetectSource(bool isWsl2)
    {
        if (IsContainer())
        {
            return new SystemSource.Proc();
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
            return File.Exists(path)
                ? new Option<string>.Some(File.ReadAllText(path))
                : new Option<string>.None();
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
        var candidates = PowerShellOnPath.Concat(PowerShellPaths.Where(File.Exists));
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
