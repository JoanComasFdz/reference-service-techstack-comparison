using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace PerformanceTester.ApiLoadTesting;

/// <summary>
/// Registers the ApiLoadTesting slice.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="ApiLoadTester"/> and <see cref="ApiWarmup"/> as singletons. Neither keeps state between
    /// runs; the warmup's HTTP client lives as long as the container.
    /// </summary>
    /// <param name="services">Service collection.</param>
    /// <returns>The service collection, for chaining.</returns>
    public static IServiceCollection AddApiLoadTesting(this IServiceCollection services)
    {
        services.AddSingleton(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<ApiLoadTester>>();
            return new ApiLoadTester(logger);
        });
        services.AddSingleton(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<ApiWarmup>>();
            return new ApiWarmup(logger);
        });

        return services;
    }
}
