using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ProcessFinding;
using PerformanceTester.Infrastructure.Queues;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.Infrastructure;

/// <summary>
/// Registers the Infrastructure slice.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="ServiceDiscovery"/>, <see cref="DatabaseCleaner"/> and <see cref="QueueCleaner"/> as
    /// singletons.
    /// </summary>
    /// <param name="services">Service collection.</param>
    /// <param name="postgresConnectionString">PostgreSQL connection string to the server.</param>
    /// <param name="rabbitMqConnectionString">RabbitMQ connection string, <c>amqp://user:password@host:port/vhost</c>.</param>
    /// <param name="rabbitMqManagementPort">The RabbitMQ Management API port; inferred from the AMQP port when not given.</param>
    /// <returns>The service collection, for chaining.</returns>
    /// <exception cref="PlatformNotSupportedException">When not running on Linux, macOS or Windows.</exception>
    /// <exception cref="ArgumentException">When a connection string is invalid.</exception>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string postgresConnectionString,
        string rabbitMqConnectionString,
        Port? rabbitMqManagementPort = null)
    {
        // The host can't run on another platform or with an invalid connection string, so they fail the registration.
        SupportedPlatform platform = OperatingSystem.IsLinux() ? new SupportedPlatform.Linux()
            : OperatingSystem.IsMacOS() ? new SupportedPlatform.MacOS()
            : OperatingSystem.IsWindows() ? new SupportedPlatform.Windows()
            : throw new PlatformNotSupportedException(
                $"Platform {RuntimeInformation.OSDescription} is not supported. Only Linux, macOS and Windows are supported.");
        var postgres = PostgresConnectionString.Parse(postgresConnectionString).Match(
            success => success.Value,
            failure => throw new ArgumentException(failure.Error, nameof(postgresConnectionString)));
        Option<Port> managementPort = rabbitMqManagementPort is { } port
            ? new Option<Port>.Some(port)
            : new Option<Port>.None();
        var managementApi = ManagementApi.Parse(rabbitMqConnectionString, managementPort).Match(
            success => success.Value,
            failure => throw new ArgumentException(failure.Error, nameof(rabbitMqConnectionString)));

        services.AddSingleton(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<ServiceDiscovery>>();
            return new ServiceDiscovery(platform, logger);
        });
        services.AddSingleton(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<DatabaseCleaner>>();
            return new DatabaseCleaner(postgres, logger);
        });
        services.AddSingleton(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<QueueCleaner>>();
            return new QueueCleaner(managementApi, logger);
        });

        return services;
    }
}
