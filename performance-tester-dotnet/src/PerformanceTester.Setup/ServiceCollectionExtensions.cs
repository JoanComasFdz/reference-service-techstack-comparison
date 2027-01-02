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
    /// Registers <see cref="ServiceDiscovery"/>, <see cref="DatabaseCleaner"/>, <see cref="RowCounter"/>,
    /// <see cref="QueueCleaner"/>, <see cref="ServiceLauncher"/>, <see cref="DatabaseCreator"/>,
    /// <see cref="DatabaseSeeder"/> and the
    /// <see cref="CommandRunner"/> (from Infrastructure, shared with the slices) as singletons.
    /// </summary>
    /// <param name="services">Service collection.</param>
    /// <param name="postgresConnectionString">PostgreSQL connection string to the server.</param>
    /// <param name="rabbitMqConnectionString">RabbitMQ connection string, <c>amqp://user:password@host:port/vhost</c>, with a user and a password.</param>
    /// <param name="rabbitMqManagementPort">The RabbitMQ Management API port, on the AMQP connection string's host.</param>
    /// <returns>The service collection, for chaining.</returns>
    /// <exception cref="PlatformNotSupportedException">When not running on Linux or Windows.</exception>
    /// <exception cref="ArgumentException">When the RabbitMQ connection string has no user and password, which the Management API needs.</exception>
    public static IServiceCollection AddSetup(
        this IServiceCollection services,
        PostgresConnectionString postgresConnectionString,
        RabbitMqConnectionString rabbitMqConnectionString,
        Port rabbitMqManagementPort)
    {
        // The host can't run on another platform or without the Management API's credentials, so they fail the registration.
        SupportedPlatform platform = OperatingSystem.IsLinux() ? new SupportedPlatform.Linux()
            : OperatingSystem.IsWindows() ? new SupportedPlatform.Windows()
            : throw new PlatformNotSupportedException(
                $"Platform {RuntimeInformation.OSDescription} is not supported. Only Linux and Windows are supported.");
        var managementApi = ManagementApi.Parse(rabbitMqConnectionString, rabbitMqManagementPort)
            .ValueOr(error => throw new ArgumentException(error, nameof(rabbitMqConnectionString)));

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
            var logger = sp.GetRequiredService<ILogger<RowCounter>>();
            return new RowCounter(postgresConnectionString, logger);
        });
        services.AddSingleton(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<QueueCleaner>>();
            return new QueueCleaner(managementApi, logger);
        });
        services.AddSingleton(sp =>
        {
            var commands = sp.GetRequiredService<CommandRunner>();
            var logger = sp.GetRequiredService<ILogger<ServiceLauncher>>();
            var loggerFactory = sp.GetRequiredService<ILoggerFactory>();
            return new ServiceLauncher(postgresConnectionString, rabbitMqConnectionString, commands, logger, loggerFactory);
        });
        services.AddSingleton(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<DatabaseCreator>>();
            return new DatabaseCreator(postgresConnectionString, logger);
        });
        services.AddSingleton(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<DatabaseSeeder>>();
            return new DatabaseSeeder(postgresConnectionString, logger);
        });

        return services;
    }
}
