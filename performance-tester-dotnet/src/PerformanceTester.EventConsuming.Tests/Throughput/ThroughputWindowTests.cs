using PerformanceTester.EventConsuming.Throughput;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.EventConsuming.Tests.Throughput;

public sealed class ThroughputWindowTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    private static DateTimeOffset At(int milliseconds) => Start.AddMilliseconds(milliseconds);

    private static ThroughputWindow After(int events, int lastEventAtMs)
    {
        var window = ThroughputWindow.StartingAt(Start);
        var lastEventAt = At(lastEventAtMs);
        for (var received = 1; received <= events; received++)
        {
            window = window.Record(lastEventAt).Window;
        }

        return window;
    }

    [Fact]
    public void Record_WithinTheSamplingInterval_ShouldCountWithoutSampling()
    {
        var window = ThroughputWindow.StartingAt(Start);
        var now = At(100);
        var step = window.Record(now);
        var expected = ThroughputWindow.StartingAt(Start) with { Total = 1 };
        Assert.Equal(expected, step.Window);
        Assert.IsType<Option<EventThroughputSample>.None>(step.Sample);
    }

    [Fact]
    public void Record_WhenTheIntervalHasPassed_ShouldSampleTheWindowAndStartANewOne()
    {
        // 99 events in the first 400 ms, the 100th at 500 ms: 100 events in 0.5 s.
        var window = After(events: 99, lastEventAtMs: 400);
        var now = At(500);
        var rate = EventsPerSecond.Parse(200.0).OrThrow();
        var count = EventCount.Parse(100).OrThrow();
        var sample = new EventThroughputSample(now, rate, count);
        var sampledWindow = new SampledWindow(Start, 0);
        var lastSampled = new Option<SampledWindow>.Some(sampledWindow);
        var nextWindow = new ThroughputWindow(now, 100, 100, lastSampled);
        var sampled = new Option<EventThroughputSample>.Some(sample);
        var expected = new ThroughputStep(nextWindow, sampled);

        var step = window.Record(now);
        Assert.Equal(expected, step);
    }

    [Fact]
    public void Record_AfterASample_ShouldMeasureOnlyTheNewWindow()
    {
        var firstSampleAt = At(500);
        var window = After(events: 99, lastEventAtMs: 400).Record(firstSampleAt).Window;
        var secondWindowEventsAt = At(700);
        for (var received = 1; received < 50; received++)
        {
            window = window.Record(secondWindowEventsAt).Window;
        }

        // 50 events in the second window, from 500 ms to 1000 ms: 100 events per second, 150 in all.
        var now = At(1000);
        var step = window.Record(now);
        var sample = Assert.IsType<Option<EventThroughputSample>.Some>(step.Sample).Value;
        Assert.Equal(100.0, sample.ThroughputEventsPerSecond.Value);
        Assert.Equal(150, sample.CumulativeEventCount.Value);
    }

    [Fact]
    public void Flush_WithoutAnEarlierSample_ShouldSampleTheShortWindowOnItsOwn()
    {
        // 10 events in 100 ms: shorter than the sampling interval, and the run's only sample.
        var window = After(events: 10, lastEventAtMs: 50);
        var now = At(100);
        var step = window.Flush(now);
        var sample = Assert.IsType<Option<EventThroughputSample>.Some>(step.Sample).Value;
        Assert.Equal(100.0, sample.ThroughputEventsPerSecond.Value);
        Assert.Equal(10, sample.CumulativeEventCount.Value);
        Assert.False(step.ReplacesLastSample);
    }

    [Fact]
    public void Flush_WithinTheSameTickAndWithoutAnEarlierSample_ShouldStayFinite()
    {
        var window = After(events: 5, lastEventAtMs: 0);
        var step = window.Flush(Start);
        var sample = Assert.IsType<Option<EventThroughputSample>.Some>(step.Sample).Value;
        Assert.Equal(5000.0, sample.ThroughputEventsPerSecond.Value); // 5 events over the 1 ms minimum
    }

    [Fact]
    public void Flush_AShortWindowAfterASample_ShouldReplaceTheLastSampleWithOneCoveringBoth()
    {
        // 100 events sampled at 500 ms, then a burst of 50 within 1 ms: alone, 50,000 events/s.
        var firstSampleAt = At(500);
        var window = After(events: 99, lastEventAtMs: 400).Record(firstSampleAt).Window;
        var burstAt = At(501);
        for (var received = 1; received <= 50; received++)
        {
            window = window.Record(burstAt).Window;
        }

        var step = window.Flush(burstAt);

        // 150 events from 0 to 501 ms.
        var sample = Assert.IsType<Option<EventThroughputSample>.Some>(step.Sample).Value;
        Assert.Equal(150 / 0.501, sample.ThroughputEventsPerSecond.Value, precision: 6);
        Assert.Equal(150, sample.CumulativeEventCount.Value);
        Assert.Equal(burstAt, sample.Timestamp);
        Assert.True(step.ReplacesLastSample);
    }

    [Fact]
    public void Flush_AWindowOfAtLeastTheSamplingInterval_ShouldAddASample()
    {
        // 100 events sampled at 500 ms, then 10 more by 600 ms and the flush at 1000 ms.
        var firstSampleAt = At(500);
        var window = After(events: 99, lastEventAtMs: 400).Record(firstSampleAt).Window;
        var eventsAt = At(600);
        for (var received = 1; received <= 10; received++)
        {
            window = window.Record(eventsAt).Window;
        }

        var flushAt = At(1000);
        var step = window.Flush(flushAt);
        var sample = Assert.IsType<Option<EventThroughputSample>.Some>(step.Sample).Value;
        Assert.Equal(20.0, sample.ThroughputEventsPerSecond.Value);
        Assert.Equal(110, sample.CumulativeEventCount.Value);
        Assert.False(step.ReplacesLastSample);
    }

    [Fact]
    public void Flush_WithNoNewEvents_ShouldNotSample()
    {
        var window = ThroughputWindow.StartingAt(Start);
        var now = At(2000);
        var step = window.Flush(now);
        Assert.Equal(window, step.Window);
        Assert.IsType<Option<EventThroughputSample>.None>(step.Sample);
    }
}
