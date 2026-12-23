using System.Net.Sockets;
using RabbitMQ.Client.Exceptions;

namespace PerformanceTester.EventPublishing.RabbitMq;

/// <summary>
/// The exceptions RabbitMQ.Client throws when the broker can't be reached or a connection closes. They are expected
/// outcomes, turned into failures; any other exception is a bug and propagates.
/// </summary>
internal static class BrokerErrors
{
    /// <summary>
    /// Whether <paramref name="exception"/> means the broker couldn't be reached (including refused credentials), or
    /// the connection or channel was closed by the broker or the network.
    /// </summary>
    /// <remarks>
    /// EventConsuming's <c>EventConsumer.IsClosed</c> lists the same RabbitMQ.Client exceptions for the consumer. The
    /// slices can't share the list (the kernel references no package, and slices don't reference each other): change
    /// both together.
    /// </remarks>
    public static bool IsExpected(Exception exception)
    {
        return exception is BrokerUnreachableException
            or OperationInterruptedException
            or AlreadyClosedException
            or IOException
            or SocketException;
    }
}
