using Microsoft.Extensions.DependencyInjection;
using PerformanceTester.Reporting.Commands;
using PerformanceTester.Reporting.Linux;
using PerformanceTester.Reporting.Mac;
using PerformanceTester.Reporting.Windows;

namespace PerformanceTester.Reporting;

/// <summary>
/// Extension methods for registering Reporting services with dependency injection.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds Reporting services to the service collection.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection for chaining.</returns>
    /// <exception cref="PlatformNotSupportedException">On a platform other than Linux, macOS and Windows.</exception>
    /// <remarks>
    /// The system information detector for this platform is chosen here, once.
    /// </remarks>
    public static IServiceCollection AddReporting(this IServiceCollection services)
    {
        services.AddSingleton<CommandRunner>();
        if (OperatingSystem.IsWindows())
        {
            services.AddSingleton<ISystemInfoDetector, WindowsSystemInfoDetector>();
        }
        else if (OperatingSystem.IsLinux())
        {
            services.AddSingleton<ISystemInfoDetector, LinuxSystemInfoDetector>();
        }
        else if (OperatingSystem.IsMacOS())
        {
            services.AddSingleton<ISystemInfoDetector, MacSystemInfoDetector>();
        }
        else
        {
            throw new PlatformNotSupportedException(
                "Only Linux, macOS and Windows are supported.");
        }

        services.AddSingleton<ReportGenerator>();
        services.AddSingleton<TestReportLoader>();
        services.AddSingleton(sp =>
        {
            var logger = sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<ChartGenerator>>();
            return new ChartGenerator(logger);
        });
        services.AddSingleton<ComparisonReportGenerator>();

        return services;
    }
}
