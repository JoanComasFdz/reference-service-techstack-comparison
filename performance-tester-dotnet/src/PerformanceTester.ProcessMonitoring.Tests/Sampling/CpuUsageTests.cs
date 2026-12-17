using PerformanceTester.Functional;
using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.ProcessMonitoring.Sampling;

namespace PerformanceTester.ProcessMonitoring.Tests.Sampling;

public sealed class CpuUsageTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 17, 0, 0, 0, TimeSpan.Zero);

    private static CpuCount Cores(int count) => CpuCount.Parse(count).OrThrow();

    private static CpuSample ReadingAt(int cpuMilliseconds, int elapsedMilliseconds)
    {
        var cpuTime = TimeSpan.FromMilliseconds(cpuMilliseconds);
        var readAt = Start.AddMilliseconds(elapsedMilliseconds);

        return new CpuSample(cpuTime, readAt);
    }

    [Fact]
    public void CalculatePercent_WhenProcessUsedHalfOfOneCore_ShouldReturnFifty()
    {
        var previous = ReadingAt(cpuMilliseconds: 1000, elapsedMilliseconds: 0);
        var current = ReadingAt(cpuMilliseconds: 1250, elapsedMilliseconds: 500);
        var cores = Cores(4);

        var percent = CpuUsage.CalculatePercent(previous, current, cores);

        Assert.Equal(50.0, percent.Value, precision: 6);
    }

    [Fact]
    public void CalculatePercent_WhenProcessUsedTwoCores_ShouldExceedOneHundred()
    {
        var previous = ReadingAt(cpuMilliseconds: 0, elapsedMilliseconds: 0);
        var current = ReadingAt(cpuMilliseconds: 1000, elapsedMilliseconds: 500);
        var cores = Cores(4);

        var percent = CpuUsage.CalculatePercent(previous, current, cores);

        Assert.Equal(200.0, percent.Value, precision: 6);
    }

    [Fact]
    public void CalculatePercent_WhenAboveAllCores_ShouldClampToProcessorCountTimesOneHundred()
    {
        var previous = ReadingAt(cpuMilliseconds: 0, elapsedMilliseconds: 0);
        var current = ReadingAt(cpuMilliseconds: 5000, elapsedMilliseconds: 500);
        var cores = Cores(2);

        var percent = CpuUsage.CalculatePercent(previous, current, cores);

        Assert.Equal(200.0, percent.Value);
    }

    [Fact]
    public void CalculatePercent_WhenCpuTimeWentBackwards_ShouldReturnZero()
    {
        var previous = ReadingAt(cpuMilliseconds: 1000, elapsedMilliseconds: 0);
        var current = ReadingAt(cpuMilliseconds: 900, elapsedMilliseconds: 500);
        var cores = Cores(2);

        var percent = CpuUsage.CalculatePercent(previous, current, cores);

        Assert.Equal(0.0, percent.Value);
    }

    [Fact]
    public void CalculatePercent_WhenNoTimePassed_ShouldReturnZero()
    {
        var previous = ReadingAt(cpuMilliseconds: 1000, elapsedMilliseconds: 0);
        var current = ReadingAt(cpuMilliseconds: 1500, elapsedMilliseconds: 0);
        var cores = Cores(2);

        var percent = CpuUsage.CalculatePercent(previous, current, cores);

        Assert.Equal(0.0, percent.Value);
    }
}
