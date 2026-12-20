using PerformanceTester.Infrastructure.Messaging;
using RabbitMQ.Client;

namespace PerformanceTester.EventPublishing.RabbitMq;

/// <summary>
/// Where the events go: the topic exchange the reference services bind their queues to, and the routing key.
/// </summary>
internal static class Exchange
{
    /// <summary>The exchange name.</summary>
    public const string Name = ReferenceServiceExchange.Name;

    /// <summary>The routing key of every published event.</summary>
    public const string RoutingKey = "instrument.status.changed";

    /// <summary><see cref="Name"/>, encoded once instead of on every publish.</summary>
    public static CachedString CachedName { get; } = new(Name);

    /// <summary><see cref="RoutingKey"/>, encoded once instead of on every publish.</summary>
    public static CachedString CachedRoutingKey { get; } = new(RoutingKey);
}
