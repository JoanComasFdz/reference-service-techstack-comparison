using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace PerformanceTester.ProcessMonitoring;

/// <summary>
/// Registers the ProcessMonitoring slice.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="ProcessMonitor"/> as a singleton and as a hosted service.
    /// It starts with the host and waits for <see cref="ProcessMonitor.StartMonitoringAsync"/>
    /// to name the process, which the caller usually discovers after the host has started.
    /// </summary>
    /// <param name="services">Service collection.</param>
    /// <param name="samplingInterval">Time between samples (default: 500 ms).</param>
    /// <returns>The service collection, for chaining.</returns>
    public static IServiceCollection AddProcessMonitoring(
        this IServiceCollection services,
        TimeSpan? samplingInterval = null)
    {
        var interval = samplingInterval ?? TimeSpan.FromMilliseconds(500);

        services.AddSingleton(sp => new ProcessMonitor(interval, sp.GetRequiredService<ILogger<ProcessMonitor>>()));
        services.AddHostedService(sp => sp.GetRequiredService<ProcessMonitor>());

        return services;
    }
}
