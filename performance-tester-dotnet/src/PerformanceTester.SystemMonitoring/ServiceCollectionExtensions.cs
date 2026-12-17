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
    /// Registers <see cref="SystemMonitor"/> as a singleton and as a hosted service. It starts with the host and waits
    /// for <see cref="SystemMonitor.StartMonitoringAsync"/>.
    /// </summary>
    /// <param name="services">Service collection.</param>
    /// <param name="samplingInterval">The time between samples; 500 ms when not given.</param>
    /// <returns>The service collection, for chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException">When <paramref name="samplingInterval"/> isn't positive.</exception>
    /// <remarks>
    /// Where the metrics come from is decided here, once, by <see cref="PlatformDetection.Detect"/>.
    /// </remarks>
    public static IServiceCollection AddSystemMonitoring(this IServiceCollection services, TimeSpan? samplingInterval = null)
    {
        var interval = samplingInterval is { } given
            ? SamplingInterval.Parse(given).Match(
                success => success.Value,
                failure => throw new ArgumentOutOfRangeException(nameof(samplingInterval), given, failure.Error))
            : SamplingInterval.Default;
        var platform = PlatformDetection.Detect();
        services.AddSingleton(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<SystemMonitor>>();
            return new SystemMonitor(platform.Source, platform.IsWsl2, interval, logger);
        });
        services.AddHostedService(sp => sp.GetRequiredService<SystemMonitor>());

        return services;
    }
}
