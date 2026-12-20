using System.Runtime.InteropServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.Commands;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.Setup.ProcessFinding;
using PerformanceTester.Setup.Queues;
using PerformanceTester.Setup.ValueObjects;

namespace PerformanceTester.Setup;

/// <summary>
/// Registers the Setup slice.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="ServiceDiscovery"/>, <see cref="DatabaseCleaner"/>, <see cref="QueueCleaner"/> and the
    /// <see cref="CommandRunner"/> (from Infrastructure, shared with the slices) as singletons.
    /// </summary>
    /// <param name="services">Service collection.</param>
    /// <param name="postgresConnectionString">PostgreSQL connection string to the server.</param>
    /// <param name="rabbitMqConnectionString">RabbitMQ connection string, <c>amqp://user:password@host:port/vhost</c>, with a user and a password.</param>
    /// <param name="rabbitMqManagementPort">The RabbitMQ Management API port; inferred from the AMQP port when not given.</param>
    /// <returns>The service collection, for chaining.</returns>
    /// <exception cref="PlatformNotSupportedException">When not running on Linux or Windows.</exception>
    /// <exception cref="ArgumentException">When the RabbitMQ connection string has no user and password, which the Management API needs.</exception>
    public static IServiceCollection AddSetup(
        this IServiceCollection services,
        PostgresConnectionString postgresConnectionString,
        RabbitMqConnectionString rabbitMqConnectionString,
        Port? rabbitMqManagementPort = null)
    {
        // The host can't run on another platform or without the Management API's credentials, so they fail the registration.
        SupportedPlatform platform = OperatingSystem.IsLinux() ? new SupportedPlatform.Linux()
            : OperatingSystem.IsWindows() ? new SupportedPlatform.Windows()
            : throw new PlatformNotSupportedException(
                $"Platform {RuntimeInformation.OSDescription} is not supported. Only Linux and Windows are supported.");
        Option<Port> managementPort = rabbitMqManagementPort is { } port
            ? new Option<Port>.Some(port)
            : new Option<Port>.None();
        var managementApi = ManagementApi.Parse(rabbitMqConnectionString, managementPort).Match(
            success => success.Value,
            failure => throw new ArgumentException(failure.Error, nameof(rabbitMqConnectionString)));

        services.TryAddSingleton<CommandRunner>();
        services.AddSingleton(sp =>
        {
            var commands = sp.GetRequiredService<CommandRunner>();
            var logger = sp.GetRequiredService<ILogger<ServiceDiscovery>>();
            return new ServiceDiscovery(platform, commands, logger);
        });
        services.AddSingleton(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<DatabaseCleaner>>();
            return new DatabaseCleaner(postgresConnectionString, logger);
        });
        services.AddSingleton(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<QueueCleaner>>();
            return new QueueCleaner(managementApi, logger);
        });

        return services;
    }
}
