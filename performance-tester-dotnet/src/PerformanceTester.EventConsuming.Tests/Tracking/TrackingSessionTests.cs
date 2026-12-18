using PerformanceTester.EventConsuming.Tracking;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.EventConsuming.Tests.Tracking;

public sealed class TrackingSessionTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan TenSeconds = TimeSpan.FromSeconds(10);

    private static TrackingSession Expecting(int expected)
    {
        var count = EventCount.Parse(expected).OrThrow();
        return TrackingSession.Start(count, TenSeconds, Start);
    }

    [Fact]
    public void OnStart_WhenEventsAreExpected_ShouldWait()
    {
        var session = Expecting(3);
        var step = session.OnStart();
        Assert.IsType<TrackingStep.Waiting>(step);
    }

    [Fact]
    public void OnStart_WhenNoEventsAreExpected_ShouldBeReachedAlready()
    {
        var session = Expecting(0);
        var step = session.OnStart();
        Assert.IsType<TrackingStep.Reached>(step);
    }

    [Fact]
    public void OnEvent_BeforeTheTarget_ShouldWaitCountingTheEventAndItsTime()
    {
        var session = Expecting(3);
        var now = Start.AddSeconds(4);
        var expected = session with { Received = 1, LastEventAt = now };

        var step = session.OnEvent(now);
        var waiting = Assert.IsType<TrackingStep.Waiting>(step);
        Assert.Equal(expected, waiting.Session);
    }

    [Fact]
    public void OnEvent_AtTheTarget_ShouldBeReached()
    {
        var session = Expecting(2) with { Received = 1 };
        var now = Start.AddSeconds(1);
        var step = session.OnEvent(now);
        var reached = Assert.IsType<TrackingStep.Reached>(step);
        Assert.Equal(2, reached.Session.Received);
    }

    [Fact]
    public void OnCheck_WithinTheTimeoutOfTheLastEvent_ShouldWait()
    {
        // 25 s since the start, but only 5 s since the last event: the timeout counts from the last event.
        var session = Expecting(10) with { Received = 4, LastEventAt = Start.AddSeconds(20) };
        var now = Start.AddSeconds(25);
        var step = session.OnCheck(now);
        Assert.IsType<TrackingStep.Waiting>(step);
    }

    [Fact]
    public void OnCheck_AtExactlyTheTimeout_ShouldStillWait()
    {
        var session = Expecting(10);
        var now = Start.Add(TenSeconds);
        var step = session.OnCheck(now);
        Assert.IsType<TrackingStep.Waiting>(step);
    }

    [Fact]
    public void OnCheck_PastTheTimeout_ShouldTimeOutSayingHowManyArrived()
    {
        var session = Expecting(10) with { Received = 3, LastEventAt = Start.AddSeconds(2) };
        var now = Start.AddSeconds(12.5);
        var step = session.OnCheck(now);
        var timedOut = Assert.IsType<TrackingStep.TimedOut>(step);
        Assert.Equal("Inactivity timeout expired: No events received for 10s (received 3/10)", timedOut.Reason);
    }

    [Fact]
    public void TimeoutReason_UnderAnotherCulture_ShouldWriteTheSecondsInTheInvariantCulture()
    {
        var count = EventCount.Parse(50).OrThrow();
        var twoAndAHalfSeconds = TimeSpan.FromMilliseconds(2500);
        var session = TrackingSession.Start(count, twoAndAHalfSeconds, Start);

        var reason = Cultures.Under(Cultures.Finnish, () => session.TimeoutReason());
        Assert.Equal("Inactivity timeout expired: No events received for 2.5s (received 0/50)", reason);
    }
}
