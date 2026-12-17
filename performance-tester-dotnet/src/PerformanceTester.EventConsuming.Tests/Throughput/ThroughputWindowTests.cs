using PerformanceTester.EventConsuming.Throughput;
using PerformanceTester.Functional;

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
        var expected = new ThroughputWindow(Start, 0, 1);
        Assert.Equal(expected, step.Window);
        Assert.IsType<Option<EventThroughputSample>.None>(step.Sample);
    }

    [Fact]
    public void Record_WhenTheIntervalHasPassed_ShouldSampleTheWindowAndStartANewOne()
    {
        // 99 events in the first 400 ms, the 100th at 500 ms: 100 events in 0.5 s.
        var window = After(events: 99, lastEventAtMs: 400);
        var now = At(500);
        var sample = new EventThroughputSample(now, 200.0, 100);
        var nextWindow = new ThroughputWindow(now, 100, 100);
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
        Assert.Equal(100.0, sample.ThroughputEventsPerSecond);
        Assert.Equal(150, sample.CumulativeEventCount);
    }

    [Fact]
    public void Flush_WithEventsNotSampledYet_ShouldSampleThemWhateverTheWindowLength()
    {
        // 10 events in 100 ms: shorter than the sampling interval, so no sample until the flush.
        var window = After(events: 10, lastEventAtMs: 50);
        var now = At(100);
        var step = window.Flush(now);
        var sample = Assert.IsType<Option<EventThroughputSample>.Some>(step.Sample).Value;
        Assert.Equal(100.0, sample.ThroughputEventsPerSecond);
        Assert.Equal(10, sample.CumulativeEventCount);
    }

    [Fact]
    public void Flush_WithinTheSameTick_ShouldStayFinite()
    {
        var window = After(events: 5, lastEventAtMs: 0);
        var step = window.Flush(Start);
        var sample = Assert.IsType<Option<EventThroughputSample>.Some>(step.Sample).Value;
        Assert.Equal(5000.0, sample.ThroughputEventsPerSecond); // 5 events over the 1 ms minimum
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
