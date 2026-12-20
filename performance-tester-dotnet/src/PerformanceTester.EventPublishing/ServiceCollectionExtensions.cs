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
    public static IServiceCollection AddEventPublishing(
        this IServiceCollection services,
        RabbitMqConnectionString rabbitMqConnectionString)
    {
        services.AddSingleton(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<EventPublisher>>();
            return new EventPublisher(rabbitMqConnectionString, logger);
        });

        return services;
    }
}
