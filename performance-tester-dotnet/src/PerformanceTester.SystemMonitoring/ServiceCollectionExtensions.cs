using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PerformanceTester.SystemMonitoring.Platform;
using PerformanceTester.SystemMonitoring.ValueObjects;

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
    /// Registers <see cref="SystemMonitor"/> as a singleton and as a hosted service. It starts with the host and waits
    /// for <see cref="SystemMonitor.StartMonitoringAsync"/>.
    /// </summary>
    /// <param name="services">Service collection.</param>
    /// <param name="samplingInterval">Time between samples.</param>
    /// <returns>The service collection, for chaining.</returns>
    /// <remarks>
    /// Where the metrics come from is decided here, once, by <see cref="PlatformDetection.Detect"/>.
    /// </remarks>
    public static IServiceCollection AddSystemMonitoring(
        this IServiceCollection services,
        SamplingInterval samplingInterval)
    {
        var platform = PlatformDetection.Detect();
        services.AddSingleton(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<SystemMonitor>>();
            return new SystemMonitor(platform.Source, platform.IsWsl2, samplingInterval, logger);
        });
        services.AddHostedService(sp => sp.GetRequiredService<SystemMonitor>());

        return services;
    }
}
