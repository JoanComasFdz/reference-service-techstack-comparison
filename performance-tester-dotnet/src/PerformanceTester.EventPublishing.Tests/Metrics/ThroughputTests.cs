using PerformanceTester.EventPublishing.Metrics;
using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.EventPublishing.Tests.Metrics;

public sealed class ThroughputTests
{
    public sealed class Measure
    {
        [Fact]
        public void SomeTimeElapsed_DividesTheCountByTheElapsedSeconds()
        {
            var count = EventCount.Parse(1000).OrThrow();
            var elapsed = TimeSpan.FromSeconds(2);
            var eventsPerSecond = EventsPerSecond.Parse(500).OrThrow();
            var expected = new PublishMetrics(count, elapsed, eventsPerSecond);

            var metrics = Throughput.Measure(count, elapsed);
            Assert.Equal(expected, metrics);
        }

        [Fact]
        public void NoTimeElapsed_IsZeroInsteadOfInfinite()
        {
            var count = EventCount.Parse(10).OrThrow();
            var metrics = Throughput.Measure(count, TimeSpan.Zero);
            Assert.Equal(0.0, metrics.EventsPerSecond.Value);
        }

        [Fact]
        public void NoEventsWerePublished_IsZero()
        {
            var count = EventCount.Parse(0).OrThrow();
            var elapsed = TimeSpan.FromMilliseconds(3);
            var metrics = Throughput.Measure(count, elapsed);
            Assert.Equal(0.0, metrics.EventsPerSecond.Value);
        }
    }
}
