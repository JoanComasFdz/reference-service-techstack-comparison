using Microsoft.Extensions.DependencyInjection;

namespace PerformanceTester.Reporting;

/// <summary>
/// Extension methods for registering Reporting services with dependency injection.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds Reporting's one class, <see cref="ChartGenerator"/> (it logs). <see cref="ReportGenerator"/>,
    /// <see cref="TestReportLoader"/> and <see cref="ComparisonReportGenerator"/> hold nothing, so they are static and
    /// need no registration.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddReporting(this IServiceCollection services)
    {
        services.AddSingleton<ChartGenerator>();

        return services;
    }
}
