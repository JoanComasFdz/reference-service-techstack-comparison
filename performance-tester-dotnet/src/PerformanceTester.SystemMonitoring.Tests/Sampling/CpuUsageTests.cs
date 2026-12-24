using PerformanceTester.SystemMonitoring.Reading;
using PerformanceTester.SystemMonitoring.Sampling;

namespace PerformanceTester.SystemMonitoring.Tests.Sampling;

public sealed class CpuUsageTests
{
    public sealed class CalculateBetween
    {
        [Theory]
        [InlineData(1000, 800, 2000, 1300, 50.0)]   // 1000 ticks passed, 500 idle
        [InlineData(1000, 800, 2000, 1800, 0.0)]    // all idle
        [InlineData(1000, 800, 2000, 800, 100.0)]   // never idle
        [InlineData(1000, 800, 1000, 800, 0.0)]     // no time passed
        [InlineData(1000, 800, 900, 700, 0.0)]      // counters went back (reset): no usage, not negative
        public void AnyTwoReadings_IsTheShareOfTimeThatWasNotIdle(long previousTotal, long previousIdle, long total, long idle, double expected)
        {
            var previous = new CpuCounters(previousTotal, previousIdle);
            var current = new CpuCounters(total, idle);
            var percent = CpuUsage.CalculateBetween(previous, current);
            Assert.Equal(expected, percent);
        }

        [Fact]
        public void IdleGrewFasterThanTotal_ClampsToZero()
        {
            var previous = new CpuCounters(1000, 500);
            var current = new CpuCounters(1100, 700);
            var percent = CpuUsage.CalculateBetween(previous, current);
            Assert.Equal(0.0, percent);
        }
    }
}
