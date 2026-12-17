using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.ProcessMonitoring;

/// <summary>
/// Turns what was read from a running process into a <see cref="ProcessMetrics"/> sample.
/// </summary>
internal static class Sampling
{
    private const double BytesPerMegabyte = 1024.0 * 1024.0;

    /// <summary>
    /// Builds the sample for <paramref name="reading"/>, with CPU usage measured since
    /// <paramref name="previousCpu"/>. CPU and memory are rounded to two decimals.
    /// </summary>
    public static ProcessMetrics ToProcessMetrics(
        ProcessReading.Running reading,
        CpuSample previousCpu,
        ProcessId processId,
        string processName,
        int processorCount)
    {
        var cpuPercent = CpuUsage.CalculatePercent(previousCpu, reading.Cpu, processorCount);

        return new ProcessMetrics(
            Timestamp: reading.Cpu.Timestamp,
            ProcessId: processId,
            ProcessName: processName,
            CpuPercent: Math.Round(cpuPercent, 2),
            MemoryMB: Math.Round(reading.WorkingSetBytes / BytesPerMegabyte, 2),
            ThreadCount: reading.ThreadCount);
    }
}
