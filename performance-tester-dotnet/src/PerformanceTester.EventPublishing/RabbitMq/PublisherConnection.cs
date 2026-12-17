using RabbitMQ.Client;

namespace PerformanceTester.EventPublishing.RabbitMq;

/// <summary>
/// An open connection to RabbitMQ and the channel the events are published on. Opened and closed together.
/// </summary>
internal sealed record PublisherConnection(IConnection Connection, IChannel Channel);
