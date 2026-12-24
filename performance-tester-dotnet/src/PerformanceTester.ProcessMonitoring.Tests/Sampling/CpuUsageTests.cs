using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.ProcessMonitoring.Sampling;

namespace PerformanceTester.ProcessMonitoring.Tests.Sampling;

public sealed class CpuUsageTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 17, 0, 0, 0, TimeSpan.Zero);

    private static CpuCount ParseCores(int count) => CpuCount.Parse(count).OrThrow();

    private static CpuSample BuildReadingAt(int cpuMilliseconds, int elapsedMilliseconds)
    {
        var cpuTime = TimeSpan.FromMilliseconds(cpuMilliseconds);
        var readAt = Start.AddMilliseconds(elapsedMilliseconds);
        return new CpuSample(cpuTime, readAt);
    }

    public sealed class CalculatePercent
    {
        [Fact]
        public void ProcessUsedHalfOfOneCore_ReturnsFifty()
        {
            var previous = BuildReadingAt(cpuMilliseconds: 1000, elapsedMilliseconds: 0);
            var current = BuildReadingAt(cpuMilliseconds: 1250, elapsedMilliseconds: 500);
            var cores = ParseCores(4);
            var percent = CpuUsage.CalculatePercent(previous, current, cores);
            Assert.Equal(50.0, percent.Value, precision: 6);
        }

        [Fact]
        public void ProcessUsedTwoCores_ExceedsOneHundred()
        {
            var previous = BuildReadingAt(cpuMilliseconds: 0, elapsedMilliseconds: 0);
            var current = BuildReadingAt(cpuMilliseconds: 1000, elapsedMilliseconds: 500);
            var cores = ParseCores(4);
            var percent = CpuUsage.CalculatePercent(previous, current, cores);
            Assert.Equal(200.0, percent.Value, precision: 6);
        }

        [Fact]
        public void AboveAllCores_ClampsToProcessorCountTimesOneHundred()
        {
            var previous = BuildReadingAt(cpuMilliseconds: 0, elapsedMilliseconds: 0);
            var current = BuildReadingAt(cpuMilliseconds: 5000, elapsedMilliseconds: 500);
            var cores = ParseCores(2);
            var percent = CpuUsage.CalculatePercent(previous, current, cores);
            Assert.Equal(200.0, percent.Value);
        }

        [Fact]
        public void CpuTimeWentBackwards_ReturnsZero()
        {
            var previous = BuildReadingAt(cpuMilliseconds: 1000, elapsedMilliseconds: 0);
            var current = BuildReadingAt(cpuMilliseconds: 900, elapsedMilliseconds: 500);
            var cores = ParseCores(2);
            var percent = CpuUsage.CalculatePercent(previous, current, cores);
            Assert.Equal(0.0, percent.Value);
        }

        [Fact]
        public void NoTimePassed_ReturnsZero()
        {
            var previous = BuildReadingAt(cpuMilliseconds: 1000, elapsedMilliseconds: 0);
            var current = BuildReadingAt(cpuMilliseconds: 1500, elapsedMilliseconds: 0);
            var cores = ParseCores(2);
            var percent = CpuUsage.CalculatePercent(previous, current, cores);
            Assert.Equal(0.0, percent.Value);
        }
    }
}
