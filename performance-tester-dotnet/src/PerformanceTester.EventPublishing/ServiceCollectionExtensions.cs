using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.EventPublishing;

/// <summary>
/// Registers the EventPublishing slice.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="EventPublisher"/> as a singleton. Call <see cref="EventPublisher.ConnectAsync"/> before
    /// publishing.
    /// </summary>
    /// <param name="services">Service collection.</param>
    /// <param name="rabbitMqConnectionString">RabbitMQ connection string, such as <c>amqp://user:password@host:5672</c>.</param>
    /// <returns>The service collection, for chaining.</returns>
    /// <exception cref="ArgumentException">When <paramref name="rabbitMqConnectionString"/> is empty or not an <c>amqp://</c> or <c>amqps://</c> URI.</exception>
    public static IServiceCollection AddEventPublishing(
        this IServiceCollection services,
        string rabbitMqConnectionString)
    {
        // The host can't run without a valid connection string, so an invalid one fails the registration.
        var connectionString = RabbitMqConnectionString.Parse(rabbitMqConnectionString).Match(
            success => success.Value,
            failure => throw new ArgumentException(failure.Error, nameof(rabbitMqConnectionString)));
        services.AddSingleton(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<EventPublisher>>();
            return new EventPublisher(connectionString, logger);
        });

        return services;
    }
}
