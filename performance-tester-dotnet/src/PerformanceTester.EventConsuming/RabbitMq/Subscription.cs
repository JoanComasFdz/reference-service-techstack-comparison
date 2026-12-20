namespace PerformanceTester.EventConsuming.RabbitMq;

/// <summary>
/// What the consumer listens to on <see cref="PerformanceTester.Infrastructure.Messaging.ReferenceServiceExchange"/>: the
/// events every reference service publishes after processing one.
/// </summary>
internal static class Subscription
{
    /// <summary>The routing key of the processed events.</summary>
    public const string RoutingKey = "instrumentstatus.kpi.updated";

    /// <summary>Unacknowledged messages the broker may deliver at once.</summary>
    public const ushort PrefetchCount = 50;
}
