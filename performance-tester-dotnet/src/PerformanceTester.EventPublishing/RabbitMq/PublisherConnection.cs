using RabbitMQ.Client;

namespace PerformanceTester.EventPublishing.RabbitMq;

/// <summary>
/// An open connection to RabbitMQ and the channel the events are published on. Opened and closed together, and owns both:
/// disposing it disposes the channel, then the connection. A class, not a record: a copy (<c>with</c>) would be a
/// second owner of the same connection.
/// </summary>
internal sealed class PublisherConnection : IAsyncDisposable
{
    public PublisherConnection(IConnection connection, IChannel channel)
    {
        Connection = connection;
        Channel = channel;
    }

    public IConnection Connection { get; }

    public IChannel Channel { get; }

    public async ValueTask DisposeAsync()
    {
        await Channel.DisposeAsync();
        await Connection.DisposeAsync();
    }
}
