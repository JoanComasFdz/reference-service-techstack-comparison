using Microsoft.Extensions.Logging;
using PerformanceTester.Infrastructure.Messaging;
using PerformanceTester.Infrastructure.Time;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.EventPublishing;

/// <summary>The log events of <see cref="EventPublisher"/>.</summary>
internal static partial class EventPublisherLogs
{
    [LoggerMessage(Level = LogLevel.Information, Message = "=== Publishing {EventCount} events ===")]
    public static partial void LogPublishingStarted(this ILogger logger, EventCount eventCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Published {EventCount} events in {DurationSeconds:F2}s ({EventsPerSecond:F2} events/sec)")]
    public static partial void LogEventsPublished(this ILogger logger, EventCount eventCount, double durationSeconds, double eventsPerSecond);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Published {Published}/{EventCount} events")]
    public static partial void LogPublishingProgressed(this ILogger logger, int published, EventCount eventCount);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Already connected to RabbitMQ")]
    public static partial void LogAlreadyConnected(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Connecting to RabbitMQ at {ConnectionString}")]
    public static partial void LogConnecting(this ILogger logger, RabbitMqConnectionString connectionString);

    [LoggerMessage(Level = LogLevel.Information, Message = "RabbitMQ publisher channel created and exchange '{Exchange}' declared")]
    public static partial void LogChannelOpened(this ILogger logger, string exchange);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Not connected, nothing to disconnect")]
    public static partial void LogNothingToDisconnect(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Disconnecting from RabbitMQ")]
    public static partial void LogDisconnecting(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "RabbitMQ connection closed")]
    public static partial void LogConnectionClosed(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "RabbitMQ connection was already closed")]
    public static partial void LogConnectionAlreadyClosed(this ILogger logger, Exception exception);
}
