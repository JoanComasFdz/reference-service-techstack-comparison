using System.Net.Sockets;
using PerformanceTester.EventPublishing.RabbitMq;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitMQ.Client.Exceptions;

namespace PerformanceTester.EventPublishing.Tests.RabbitMq;

public sealed class BrokerErrorsTests
{
    private static readonly ShutdownEventArgs ClosedByBroker = new(ShutdownInitiator.Peer, 320, "CONNECTION_FORCED");

    private static readonly IOException ConnectionRefused = new("Connection refused");

    public static TheoryData<Exception> Expected =>
    [
        new BrokerUnreachableException(ConnectionRefused),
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

    public sealed class IsExpected
    {
        [Theory]
        [MemberData(nameof(Expected), MemberType = typeof(BrokerErrorsTests))]
        public void TheBrokerIsUnreachableOrClosedTheConnection_IsTrue(Exception exception)
        {
            var expected = BrokerErrors.IsExpected(exception);
            Assert.True(expected);
        }

        [Theory]
        [MemberData(nameof(Unexpected), MemberType = typeof(BrokerErrorsTests))]
        public void ItIsABugOrACancellation_IsFalse(Exception exception)
        {
            var expected = BrokerErrors.IsExpected(exception);
            Assert.False(expected);
        }
    }
}
