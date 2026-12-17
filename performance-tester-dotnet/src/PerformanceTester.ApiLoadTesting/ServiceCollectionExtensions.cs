using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace PerformanceTester.ApiLoadTesting;

/// <summary>
/// Registers the ApiLoadTesting slice.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="ApiLoadTester"/> as a singleton. It keeps no state between runs.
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

        return services;
    }
}
