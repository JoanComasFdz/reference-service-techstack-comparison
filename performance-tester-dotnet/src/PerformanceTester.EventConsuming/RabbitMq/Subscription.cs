namespace PerformanceTester.EventConsuming.RabbitMq;

/// <summary>
/// What the consumer listens to: the events every reference service publishes after processing one.
/// </summary>
internal static class Subscription
{
    /// <summary>The topic exchange the services publish to.</summary>
    public const string Exchange = "referenceservice.comparison";

    /// <summary>The routing key of the processed events.</summary>
    public const string RoutingKey = "instrumentstatus.kpi.updated";

    /// <summary>Unacknowledged messages the broker may deliver at once.</summary>
    public const ushort PrefetchCount = 50;
}
