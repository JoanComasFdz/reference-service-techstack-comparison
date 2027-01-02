namespace PerformanceTester.Infrastructure.Messaging;

/// <summary>
/// How the exchange of a service profile is declared: a durable topic exchange, which the broker keeps when its last
/// queue unbinds. The publisher declares it before sending and the consumer before binding its queue.
/// </summary>
/// <remarks>
/// The reference services in <c>implementations/</c> declare their exchange with the same type, durability and
/// auto-delete, in their own languages. They can't share this code; RabbitMQ refuses a second declaration with other
/// settings (406 PRECONDITION_FAILED), so a service that differs fails its run at the first declaration. Change them
/// together, and the contract in <c>implementations/README.md</c>.
/// </remarks>
public static class TopicExchange
{
    /// <summary>The exchange type, RabbitMQ's <c>topic</c>.</summary>
    public const string Type = "topic";

    /// <summary>Whether the exchange survives a broker restart.</summary>
    public const bool Durable = true;

    /// <summary>Whether the broker deletes the exchange when its last queue unbinds.</summary>
    public const bool AutoDelete = false;
}
