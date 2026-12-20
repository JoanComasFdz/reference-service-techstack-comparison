using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.ProcessMonitoring.ValueObjects;

namespace PerformanceTester.ProcessMonitoring;

/// <summary>
/// Registers the ProcessMonitoring slice.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="ProcessMonitor"/>, sampling every <see cref="SamplingInterval.Default"/> (500 ms).
    /// </summary>
    /// <inheritdoc cref="AddProcessMonitoring(IServiceCollection, SamplingInterval)"/>
    public static IServiceCollection AddProcessMonitoring(this IServiceCollection services) =>
        services.AddProcessMonitoring(SamplingInterval.Default);

    /// <summary>
    /// Registers <see cref="ProcessMonitor"/> as a singleton and as a hosted service.
    /// It starts with the host and waits for <see cref="ProcessMonitor.StartMonitoringAsync"/>
    /// to name the process, which the caller usually discovers after the host has started.
    /// </summary>
    /// <param name="services">Service collection.</param>
    /// <param name="samplingInterval">Time between samples.</param>
    /// <returns>The service collection, for chaining.</returns>
    public static IServiceCollection AddProcessMonitoring(
        this IServiceCollection services,
        SamplingInterval samplingInterval)
    {
        services.AddSingleton(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<ProcessMonitor>>();
            return new ProcessMonitor(samplingInterval, logger);
        });
        services.AddHostedService(sp => sp.GetRequiredService<ProcessMonitor>());

        return services;
    }
}
