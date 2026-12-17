using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.ProcessMonitoring.Tests;

public sealed class SamplingTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 17, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ToProcessMetrics_ShouldRoundCpuAndMemoryAndKeepTheReadingTime()
    {
        var previousCpu = new CpuSample(TimeSpan.Zero, Start);
        var reading = new ProcessReading.Running(
            Cpu: new CpuSample(TimeSpan.FromMilliseconds(100), Start.AddMilliseconds(300)),
            WorkingSetBytes: 150_000_000,
            ThreadCount: 12);
        var processId = ProcessId.FromInt(42);

        var metrics = Sampling.ToProcessMetrics(reading, previousCpu, processId, "goReferenceService", processorCount: 8);

        Assert.Equal(
            new ProcessMetrics(
                Timestamp: Start.AddMilliseconds(300),
                ProcessId: processId,
                ProcessName: "goReferenceService",
                CpuPercent: 33.33,
                MemoryMB: 143.05,
                ThreadCount: 12),
            metrics);
    }
}
