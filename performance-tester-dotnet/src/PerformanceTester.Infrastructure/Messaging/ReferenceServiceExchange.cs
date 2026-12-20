namespace PerformanceTester.Infrastructure.Messaging;

/// <summary>
/// The topic exchange every reference service binds its queue to and publishes its processed events on: the publisher
/// sends to it, the consumer listens on it, and the report names it.
/// </summary>
public static class ReferenceServiceExchange
{
    /// <summary>The exchange name.</summary>
    public const string Name = "referenceservice.comparison";
}
