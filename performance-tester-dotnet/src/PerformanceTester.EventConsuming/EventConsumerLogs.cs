using Microsoft.Extensions.Logging;
using PerformanceTester.EventConsuming.ValueObjects;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.EventConsuming;

/// <summary>The log events of <see cref="EventConsumer"/>.</summary>
internal static partial class EventConsumerLogs
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "EventConsumer already connected to RabbitMQ")]
    public static partial void LogAlreadyConnected(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "EventConsumer connecting to RabbitMQ at {ConnectionString}")]
    public static partial void LogConnecting(this ILogger logger, RabbitMqConnectionString connectionString);

    [LoggerMessage(Level = LogLevel.Information, Message = "✓ Consuming queue '{QueueName}', bound to '{Exchange}' with routing key '{RoutingKey}'")]
    public static partial void LogConsuming(this ILogger logger, QueueName queueName, string exchange, string routingKey);

    [LoggerMessage(Level = LogLevel.Information, Message = "=== Starting event tracking: expecting {EventCount} events, inactivity timeout: {TimeoutSeconds}s ===")]
    public static partial void LogTrackingStarted(this ILogger logger, EventCount eventCount, double timeoutSeconds);

    [LoggerMessage(Level = LogLevel.Information, Message = "✓ Target count reached: {Received}/{EventCount} events")]
    public static partial void LogTargetReached(this ILogger logger, int received, EventCount eventCount);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Could not acknowledge an event: the channel is closed")]
    public static partial void LogAcknowledgementSkipped(this ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "EventConsumer disconnecting from RabbitMQ...")]
    public static partial void LogDisconnecting(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "RabbitMQ connection was already closed")]
    public static partial void LogConnectionAlreadyClosed(this ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "✓ EventConsumer disconnected")]
    public static partial void LogDisconnected(this ILogger logger);
}
