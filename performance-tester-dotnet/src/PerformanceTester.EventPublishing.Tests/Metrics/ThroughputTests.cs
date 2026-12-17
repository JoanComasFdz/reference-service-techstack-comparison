using PerformanceTester.EventPublishing.Metrics;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.EventPublishing.Tests.Metrics;

public sealed class ThroughputTests
{
    [Fact]
    public void Measure_ShouldDivideTheCountByTheElapsedSeconds()
    {
        var count = EventCount.Create(1000).OrThrow();
        var elapsed = TimeSpan.FromSeconds(2);
        var eventsPerSecond = EventsPerSecond.Create(500).OrThrow();
        var expected = new PublishMetrics(count, elapsed, eventsPerSecond);

        var metrics = Throughput.Measure(count, elapsed);
        Assert.Equal(expected, metrics);
    }

    [Fact]
    public void Measure_WhenNoTimeElapsed_ShouldBeZeroInsteadOfInfinite()
    {
        var count = EventCount.Create(10).OrThrow();
        var metrics = Throughput.Measure(count, TimeSpan.Zero);
        Assert.Equal(0.0, metrics.EventsPerSecond.Value);
    }

    [Fact]
    public void Measure_WhenNoEventsWerePublished_ShouldBeZero()
    {
        var count = EventCount.Create(0).OrThrow();
        var elapsed = TimeSpan.FromMilliseconds(3);
        var metrics = Throughput.Measure(count, elapsed);
        Assert.Equal(0.0, metrics.EventsPerSecond.Value);
    }
}
