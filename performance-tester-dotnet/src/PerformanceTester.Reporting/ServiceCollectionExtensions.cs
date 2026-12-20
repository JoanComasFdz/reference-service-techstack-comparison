using Microsoft.Extensions.DependencyInjection;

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
    public static IServiceCollection AddReporting(this IServiceCollection services)
    {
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
