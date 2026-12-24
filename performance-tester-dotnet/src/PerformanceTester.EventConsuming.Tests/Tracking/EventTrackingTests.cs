using PerformanceTester.EventConsuming.Tracking;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.EventConsuming.Tests.Tracking;

public sealed class EventTrackingTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    private static readonly TimeSpan TenSeconds = TimeSpan.FromSeconds(10);

    private static DateTimeOffset ToTime(int milliseconds) => Start.AddMilliseconds(milliseconds);

    private static readonly DateTimeOffset Ms100 = ToTime(100);

    private static readonly DateTimeOffset Ms500 = ToTime(500);

    private static readonly DateTimeOffset Ms501 = ToTime(501);

    private static readonly DateTimeOffset Ms600 = ToTime(600);

    private static readonly DateTimeOffset Ms1000 = ToTime(1000);

    private static readonly DateTimeOffset Ms1100 = ToTime(1100);

    private static readonly DateTimeOffset Ms1500 = ToTime(1500);

    private static EventThroughputSample Sample(DateTimeOffset at, double eventsPerSecond, int total)
    {
        var rate = EventsPerSecond.Parse(eventsPerSecond).OrThrow();
        var count = EventCount.Parse(total).OrThrow();
        return new EventThroughputSample(at, rate, count);
    }

    private static EventTracking StartExpecting(int expected)
    {
        var count = EventCount.Parse(expected).OrThrow();
        return EventTracking.Start(count, TenSeconds, Start);
    }

    /// <summary>A tick at <paramref name="nowMs"/>, the last of <paramref name="received"/> events at the same time.</summary>
    private static Tick BuildTickAt(int nowMs, int received)
    {
        var now = ToTime(nowMs);
        return new Tick(now, received, now);
    }

    private static EventTracking DecideWaitingAfter(EventTracking tracking, Tick tick)
    {
        var decision = tracking.Decide(tick);
        return Assert.IsType<TrackingDecision.Waiting>(decision).Next;
    }

    private static TrackingDecision.Reached DecideReachedAfter(EventTracking tracking, Tick tick)
    {
        var decision = tracking.Decide(tick);
        return Assert.IsType<TrackingDecision.Reached>(decision);
    }

    /// <summary>A call expecting <paramref name="expected"/> events, sampled at 500 ms after the first 100.</summary>
    private static EventTracking SampleAt500Ms(int expected)
    {
        var tracking = StartExpecting(expected);
        var tick = BuildTickAt(500, received: 100);
        return DecideWaitingAfter(tracking, tick);
    }

    public sealed class Decide
    {
        // ---- Reached and timed out ----

        [Fact]
        public void NoEventsAreExpected_IsReachedAtOnceWithoutASample()
        {
            var tracking = StartExpecting(0);
            var tick = new Tick(Start, 0, Start);
            var decision = tracking.Decide(tick);
            var reached = Assert.IsType<TrackingDecision.Reached>(decision);
            Assert.Empty(reached.Final.Samples);
        }

        [Fact]
        public void BeforeTheTarget_WaitsSayingHowManyArrived()
        {
            var tracking = StartExpecting(3);
            var tick = BuildTickAt(100, received: 1);
            var decision = tracking.Decide(tick);
            var waiting = Assert.IsType<TrackingDecision.Waiting>(decision);
            Assert.Equal(1, waiting.Received);
        }

        [Fact]
        public void AtTheTarget_IsReached()
        {
            var tracking = StartExpecting(2);
            var tick = BuildTickAt(100, received: 2);
            var decision = tracking.Decide(tick);
            var reached = Assert.IsType<TrackingDecision.Reached>(decision);
            Assert.Equal(2, reached.Received);
        }

        [Fact]
        public void WithinTheTimeoutOfTheLastEvent_Waits()
        {
            // 25 s since the start, but only 5 s since the last event: the timeout counts from the last event.
            var tracking = StartExpecting(10);
            var lastEventAt = Start.AddSeconds(20);
            var now = Start.AddSeconds(25);
            var tick = new Tick(now, 4, lastEventAt);
            var decision = tracking.Decide(tick);
            Assert.IsType<TrackingDecision.Waiting>(decision);
        }

        [Fact]
        public void AtExactlyTheTimeout_StillWaits()
        {
            var tracking = StartExpecting(10);
            var now = Start.Add(TenSeconds);
            var tick = new Tick(now, 0, Start);
            var decision = tracking.Decide(tick);
            Assert.IsType<TrackingDecision.Waiting>(decision);
        }

        [Fact]
        public void PastTheTimeout_TimesOutSayingHowManyArrived()
        {
            var tracking = StartExpecting(10);
            var lastEventAt = Start.AddSeconds(2);
            var now = Start.AddSeconds(12.5);
            var tick = new Tick(now, 3, lastEventAt);
            var decision = tracking.Decide(tick);
            var timedOut = Assert.IsType<TrackingDecision.TimedOut>(decision);
            Assert.Equal("Inactivity timeout expired: No events received for 10s (received 3/10)", timedOut.Reason);
        }

        [Fact]
        public void PastTheTimeoutButAtTheTarget_IsReached()
        {
            var tracking = StartExpecting(10);
            var now = Start.AddSeconds(30);
            var tick = new Tick(now, 10, Start);
            var decision = tracking.Decide(tick);
            Assert.IsType<TrackingDecision.Reached>(decision);
        }

        // ---- Sampling while waiting ----

        [Fact]
        public void WithinTheSamplingInterval_DoesNotSample()
        {
            var tracking = StartExpecting(1000);
            var tick = BuildTickAt(400, received: 50);
            var next = DecideWaitingAfter(tracking, tick);
            Assert.Empty(next.Samples);
        }

        [Fact]
        public void TheIntervalHasPassed_SamplesTheWindow()
        {
            // 100 events in the first 500 ms.
            var next = SampleAt500Ms(1000);
            var expected = Sample(Ms500, 200.0, 100);
            var sample = Assert.Single(next.Samples);
            Assert.Equal(expected, sample);
        }

        [Fact]
        public void AfterASample_MeasuresOnlyTheNewWindow()
        {
            // 100 events sampled at 500 ms, then 50 more by 1000 ms: 100 events per second, 150 in all.
            var tracking = SampleAt500Ms(1000);
            var second = BuildTickAt(1000, received: 150);
            var next = DecideWaitingAfter(tracking, second);
            var expected = Sample(Ms1000, 100.0, 150);
            Assert.Equal(expected, next.Samples[^1]);
        }

        [Fact]
        public void NoEventArrivedInTheWindow_KeepsItOpenUntilOneDoes()
        {
            // 100 events sampled at 500 ms, none at 1000 ms, 50 more by 1500 ms: the window spans 500 to 1500 ms.
            var sampled = SampleAt500Ms(1000);
            var quiet = new Tick(Ms1000, 100, Ms500);
            var unchanged = DecideWaitingAfter(sampled, quiet);
            Assert.Single(unchanged.Samples);

            var third = BuildTickAt(1500, received: 150);
            var next = DecideWaitingAfter(unchanged, third);
            var expected = Sample(Ms1500, 50.0, 150);
            Assert.Equal(expected, next.Samples[^1]);
        }

        // ---- The last window, at the target ----

        [Fact]
        public void AtTheTargetWithoutAnEarlierSample_SamplesTheShortWindowOnItsOwn()
        {
            // 10 events in 100 ms: shorter than the sampling interval, and the call's only sample.
            var tracking = StartExpecting(10);
            var tick = BuildTickAt(100, received: 10);
            var reached = DecideReachedAfter(tracking, tick);
            var expected = Sample(Ms100, 100.0, 10);
            var sample = Assert.Single(reached.Final.Samples);
            Assert.Equal(expected, sample);
        }

        [Fact]
        public void AtTheTargetWithinTheSameTickAndWithoutAnEarlierSample_StaysFinite()
        {
            var tracking = StartExpecting(5);
            var tick = new Tick(Start, 5, Start);
            var reached = DecideReachedAfter(tracking, tick);
            var sample = Assert.Single(reached.Final.Samples);
            Assert.Equal(5000.0, sample.ThroughputEventsPerSecond.Value); // 5 events over the 1 ms minimum
        }

        [Fact]
        public void AtTheTargetAfterAShortWindow_ReplacesTheLastSampleWithOneCoveringBoth()
        {
            // 100 events sampled at 500 ms, then a burst of 50 by 501 ms: alone, 50,000 events/s.
            var tracking = SampleAt500Ms(150);
            var burst = BuildTickAt(501, received: 150);

            var reached = DecideReachedAfter(tracking, burst);

            // 150 events from 0 to 501 ms.
            var sample = Assert.Single(reached.Final.Samples);
            Assert.Equal(150 / 0.501, sample.ThroughputEventsPerSecond.Value, precision: 6);
            Assert.Equal(150, sample.CumulativeEventCount.Value);
            Assert.Equal(Ms501, sample.Timestamp);
        }

        [Fact]
        public void AtTheTargetAfterAShortWindow_JoinsOnlyTheLastSample()
        {
            // Samples at 500 ms (100 events) and 1000 ms (200), then 20 more by 1100 ms: the last sample now spans 500 to
            // 1100 ms, 120 events.
            var sampledOnce = SampleAt500Ms(220);
            var second = BuildTickAt(1000, received: 200);
            var sampledTwice = DecideWaitingAfter(sampledOnce, second);
            var last = BuildTickAt(1100, received: 220);

            var reached = DecideReachedAfter(sampledTwice, last);

            var expectedFirst = Sample(Ms500, 200.0, 100);
            var expectedLast = Sample(Ms1100, 200.0, 220);
            EventThroughputSample[] expected = [expectedFirst, expectedLast];
            Assert.Equal(expected, reached.Final.Samples);
        }

        [Fact]
        public void AtTheTargetAfterAWindowOfAtLeastTheSamplingInterval_AddsASample()
        {
            // 100 events sampled at 500 ms, then 10 more by 1000 ms.
            var tracking = SampleAt500Ms(110);
            var last = BuildTickAt(1000, received: 110);

            var reached = DecideReachedAfter(tracking, last);

            var expected = Sample(Ms1000, 20.0, 110);
            Assert.Equal(2, reached.Final.Samples.Count);
            Assert.Equal(expected, reached.Final.Samples[^1]);
        }

        [Fact]
        public void AtTheTargetWithNoNewEventsSinceTheLastSample_DoesNotSampleAgain()
        {
            // The last events arrived before the tick that sampled them; the target is reached at the next tick.
            var sampled = SampleAt500Ms(1000);
            var expectingWhatArrived = StartExpecting(100) with { Samples = sampled.Samples };
            var later = new Tick(Ms600, 100, Ms500);
            var reached = DecideReachedAfter(expectingWhatArrived, later);
            Assert.Single(reached.Final.Samples);
        }
    }

    public sealed class DescribeTimeout
    {
        [Fact]
        public void UnderAnotherCulture_WritesTheSecondsInTheInvariantCulture()
        {
            var count = EventCount.Parse(50).OrThrow();
            var twoAndAHalfSeconds = TimeSpan.FromMilliseconds(2500);
            var tracking = EventTracking.Start(count, twoAndAHalfSeconds, Start);

            var reason = Cultures.Under(Cultures.Finnish, () => tracking.DescribeTimeout(0));
            Assert.Equal("Inactivity timeout expired: No events received for 2.5s (received 0/50)", reason);
        }
    }
}
