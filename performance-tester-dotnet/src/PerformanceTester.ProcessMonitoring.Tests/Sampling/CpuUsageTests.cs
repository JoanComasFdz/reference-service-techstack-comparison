using PerformanceTester.ProcessMonitoring.Sampling;

namespace PerformanceTester.ProcessMonitoring.Tests.Sampling;

public sealed class CpuUsageTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 17, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CalculatePercent_WhenProcessUsedHalfOfOneCore_ShouldReturnFifty()
    {
        var previous = new CpuSample(TimeSpan.FromMilliseconds(1000), Start);
        var current = new CpuSample(TimeSpan.FromMilliseconds(1250), Start.AddMilliseconds(500));

        var percent = CpuUsage.CalculatePercent(previous, current, processorCount: 4);

        Assert.Equal(50.0, percent, precision: 6);
    }

    [Fact]
    public void CalculatePercent_WhenProcessUsedTwoCores_ShouldExceedOneHundred()
    {
        var previous = new CpuSample(TimeSpan.Zero, Start);
        var current = new CpuSample(TimeSpan.FromMilliseconds(1000), Start.AddMilliseconds(500));

        var percent = CpuUsage.CalculatePercent(previous, current, processorCount: 4);

        Assert.Equal(200.0, percent, precision: 6);
    }

    [Fact]
    public void CalculatePercent_WhenAboveAllCores_ShouldClampToProcessorCountTimesOneHundred()
    {
        var previous = new CpuSample(TimeSpan.Zero, Start);
        var current = new CpuSample(TimeSpan.FromMilliseconds(5000), Start.AddMilliseconds(500));

        var percent = CpuUsage.CalculatePercent(previous, current, processorCount: 2);

        Assert.Equal(200.0, percent);
    }

    [Fact]
    public void CalculatePercent_WhenCpuTimeWentBackwards_ShouldReturnZero()
    {
        var previous = new CpuSample(TimeSpan.FromMilliseconds(1000), Start);
        var current = new CpuSample(TimeSpan.FromMilliseconds(900), Start.AddMilliseconds(500));

        var percent = CpuUsage.CalculatePercent(previous, current, processorCount: 2);

        Assert.Equal(0.0, percent);
    }

    [Fact]
    public void CalculatePercent_WhenNoTimePassed_ShouldReturnZero()
    {
        var previous = new CpuSample(TimeSpan.FromMilliseconds(1000), Start);
        var current = new CpuSample(TimeSpan.FromMilliseconds(1500), Start);

        var percent = CpuUsage.CalculatePercent(previous, current, processorCount: 2);

        Assert.Equal(0.0, percent);
    }
}
