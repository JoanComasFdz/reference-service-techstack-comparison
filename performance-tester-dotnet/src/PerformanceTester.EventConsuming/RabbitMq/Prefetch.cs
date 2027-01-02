namespace PerformanceTester.EventConsuming.RabbitMq;

/// <summary>How many of the service's events the broker may deliver to the consumer at once, unacknowledged.</summary>
internal static class Prefetch
{
    /// <summary>Unacknowledged messages the broker may deliver at once.</summary>
    public const ushort Count = 50;
}
