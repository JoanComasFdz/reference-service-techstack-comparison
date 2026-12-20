using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PerformanceTester.EventConsuming.ValueObjects;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.EventConsuming;

/// <summary>
/// Registers the EventConsuming slice.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="EventConsumer"/> as a singleton and as a hosted service: it connects when the host starts
    /// and disconnects when it stops.
    /// </summary>
    /// <param name="services">Service collection.</param>
    /// <param name="rabbitMqConnectionString">RabbitMQ connection string, such as <c>amqp://user:password@host:5672</c>.</param>
    /// <param name="queueName">The queue to declare and consume from.</param>
    /// <returns>The service collection, for chaining.</returns>
    /// <exception cref="ArgumentException">When the queue name is invalid.</exception>
    public static IServiceCollection AddEventConsuming(
        this IServiceCollection services,
        RabbitMqConnectionString rabbitMqConnectionString,
        string queueName = EventConsumer.DefaultQueueName)
    {
        // The host can't run without a valid queue name, so an invalid one fails the registration.
        var queue = QueueName.Parse(queueName).Match(
            success => success.Value,
            failure => throw new ArgumentException(failure.Error, nameof(queueName)));
        services.AddSingleton(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<EventConsumer>>();
            return new EventConsumer(rabbitMqConnectionString, queue, logger);
        });
        services.AddHostedService(sp => sp.GetRequiredService<EventConsumer>());

        return services;
    }
}
