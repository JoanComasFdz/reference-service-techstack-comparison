using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using PerformanceTester.Infrastructure.Commands;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.SystemMonitoring.Linux;
using PerformanceTester.SystemMonitoring.Platform;
using PerformanceTester.SystemMonitoring.ValueObjects;
using PerformanceTester.SystemMonitoring.Windows;

namespace PerformanceTester.SystemMonitoring;

/// <summary>
/// Registers the SystemMonitoring slice.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="SystemMonitor"/>, sampling every <see cref="SamplingInterval.Default"/> (500 ms).
    /// </summary>
    /// <inheritdoc cref="AddSystemMonitoring(IServiceCollection, SamplingInterval)"/>
    public static IServiceCollection AddSystemMonitoring(this IServiceCollection services) =>
        services.AddSystemMonitoring(SamplingInterval.Default);

    /// <summary>
    /// Registers <see cref="SystemMonitor"/> as a singleton and as a hosted service, and the
    /// <see cref="IMachineDetector"/> for this platform as a singleton. The monitor starts with the host and waits for
    /// <see cref="SystemMonitor.StartMonitoringAsync"/>.
    /// </summary>
    /// <param name="services">Service collection.</param>
    /// <param name="samplingInterval">Time between samples.</param>
    /// <returns>The service collection, for chaining.</returns>
    /// <exception cref="PlatformNotSupportedException">On a platform other than Linux and Windows.</exception>
    /// <remarks>
    /// Where the metrics come from, and whether the tester runs in WSL, is decided once, by
    /// <see cref="PlatformDetection.Detect"/>, when the monitor or the machine detector is first resolved: registering
    /// runs no command.
    /// </remarks>
    public static IServiceCollection AddSystemMonitoring(
        this IServiceCollection services,
        SamplingInterval samplingInterval)
    {
        services.TryAddSingleton<CommandRunner>();
        services.AddSingleton(sp =>
        {
            var commands = sp.GetRequiredService<CommandRunner>();
            return PlatformDetection.Detect(commands);
        });
        services.AddSingleton(sp =>
        {
            var platform = sp.GetRequiredService<DetectedPlatform>();
            var logger = sp.GetRequiredService<ILogger<SystemMonitor>>();
            return new SystemMonitor(platform.Source, platform.IsWsl2, samplingInterval, logger);
        });
        services.AddHostedService(sp => sp.GetRequiredService<SystemMonitor>());
        if (OperatingSystem.IsWindows())
        {
            services.AddSingleton<IMachineDetector, WindowsMachineDetector>();
        }
        else if (OperatingSystem.IsLinux())
        {
            services.AddSingleton<IMachineDetector>(sp =>
            {
                var platform = sp.GetRequiredService<DetectedPlatform>();
                var runner = sp.GetRequiredService<CommandRunner>();
                var logger = sp.GetRequiredService<ILogger<LinuxMachineDetector>>();
                return new LinuxMachineDetector(platform.WslVersion, runner, logger);
            });
        }
        else
        {
            throw new PlatformNotSupportedException("Only Linux and Windows are supported.");
        }

        return services;
    }
}
