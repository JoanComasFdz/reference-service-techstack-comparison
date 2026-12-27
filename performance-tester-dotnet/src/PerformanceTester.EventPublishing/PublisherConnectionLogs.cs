using Microsoft.Extensions.Logging;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.EventPublishing;

/// <summary>The log events of <see cref="PublisherConnection"/>.</summary>
internal static partial class PublisherConnectionLogs
{
    [LoggerMessage(Level = LogLevel.Information, Message = "=== Publishing {EventCount} events ===")]
    public static partial void LogPublishingStarted(this ILogger logger, EventCount eventCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Published {EventCount} events in {DurationSeconds:F2}s ({EventsPerSecond:F2} events/sec)")]
    public static partial void LogEventsPublished(this ILogger logger, EventCount eventCount, double durationSeconds, double eventsPerSecond);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Published {Published}/{EventCount} events")]
    public static partial void LogPublishingProgressed(this ILogger logger, int published, EventCount eventCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Disconnecting the publisher from RabbitMQ")]
    public static partial void LogDisconnecting(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Publisher disconnected from RabbitMQ")]
    public static partial void LogConnectionClosed(this ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "RabbitMQ publisher connection was already closed")]
    public static partial void LogConnectionAlreadyClosed(this ILogger logger, Exception exception);
}
