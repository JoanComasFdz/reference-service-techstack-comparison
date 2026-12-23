using System.Net.Sockets;
using PerformanceTester.EventConsuming.RabbitMq;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitMQ.Client.Exceptions;

namespace PerformanceTester.EventConsuming.Tests.RabbitMq;

public sealed class BrokerErrorsTests
{
    private static readonly ShutdownEventArgs ClosedByBroker = new(ShutdownInitiator.Peer, 320, "CONNECTION_FORCED");

    public static TheoryData<Exception> Closed =>
    [
        new OperationInterruptedException(ClosedByBroker),
        new AlreadyClosedException(ClosedByBroker),
        new IOException("Broken pipe"),
        new SocketException(),
    ];

    public static TheoryData<Exception> Unexpected =>
    [
        new InvalidOperationException("Not connected"),
        new NullReferenceException(),
        new OperationCanceledException(),
        new ArgumentException("bad"),
    ];

    [Theory]
    [MemberData(nameof(Closed))]
    public void IsClosed_WhenTheBrokerOrTheNetworkClosedTheConnection_ShouldBeTrue(Exception exception)
    {
        var closed = BrokerErrors.IsClosed(exception);
        Assert.True(closed);
    }

    [Theory]
    [MemberData(nameof(Unexpected))]
    public void IsClosed_WhenTheExceptionIsABug_ShouldBeFalse(Exception exception)
    {
        var closed = BrokerErrors.IsClosed(exception);
        Assert.False(closed);
    }
}
