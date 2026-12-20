namespace PerformanceTester.Infrastructure.Messaging;

/// <summary>
/// An open connection to the broker and the channel opened on it. Opened and closed together, and owns both:
/// disposing it disposes the channel, then the connection. A class, not a record: a copy (<c>with</c>) would be a
/// second owner of the same connection. Generic so that the kernel needs no messaging package: the publisher and the
/// consumer use it with RabbitMQ's <c>IConnection</c> and <c>IChannel</c>.
/// </summary>
/// <typeparam name="TConnection">The connection.</typeparam>
/// <typeparam name="TChannel">The channel opened on <typeparamref name="TConnection"/>.</typeparam>
public sealed class ChannelConnection<TConnection, TChannel> : IAsyncDisposable
    where TConnection : IAsyncDisposable
    where TChannel : IAsyncDisposable
{
    /// <summary>
    /// Takes ownership of <paramref name="connection"/> and <paramref name="channel"/>.
    /// </summary>
    public ChannelConnection(TConnection connection, TChannel channel)
    {
        Connection = connection;
        Channel = channel;
    }

    /// <summary>The connection.</summary>
    public TConnection Connection { get; }

    /// <summary>The channel opened on <see cref="Connection"/>.</summary>
    public TChannel Channel { get; }

    /// <summary>Disposes the channel, then the connection.</summary>
    public async ValueTask DisposeAsync()
    {
        await Channel.DisposeAsync();
        await Connection.DisposeAsync();
    }
}
