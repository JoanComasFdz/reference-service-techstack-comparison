using System.Net.Sockets;
using RabbitMQ.Client.Exceptions;

namespace PerformanceTester.EventConsuming.RabbitMq;

/// <summary>
/// The exceptions RabbitMQ.Client throws when a channel or connection is already closed, by the broker or the
/// network. They are expected outcomes, turned into failures; any other exception is a bug and propagates.
/// </summary>
/// <remarks>
/// EventPublishing's <c>BrokerErrors.IsExpected</c> lists the same exceptions for the publisher (plus
/// <c>BrokerUnreachableException</c>, which the consumer catches where it connects). The slices can't share the list
/// (the kernel references no package, and slices don't reference each other): change both together.
/// </remarks>
internal static class BrokerErrors
{
    /// <summary>
    /// Whether <paramref name="exception"/> means the channel or connection was closed by the broker or the network.
    /// </summary>
    public static bool IsClosed(Exception exception)
    {
        return exception is OperationInterruptedException
            or AlreadyClosedException
            or IOException
            or SocketException;
    }
}
