using RabbitMQ.Client;

namespace PerformanceTester.EventConsuming.RabbitMq;

/// <summary>
/// An open connection to RabbitMQ and the channel the consumer listens on. Opened and closed together.
/// </summary>
internal sealed record ConsumerConnection(IConnection Connection, IChannel Channel);
