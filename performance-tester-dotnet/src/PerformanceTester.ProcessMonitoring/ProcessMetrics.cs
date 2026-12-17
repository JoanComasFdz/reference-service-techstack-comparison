using PerformanceTester.Infrastructure.ValueObjects;

namespace PerformanceTester.ProcessMonitoring;

/// <summary>
/// Resource usage of a process at one point in time.
/// </summary>
/// <param name="Timestamp">When this sample was captured (UTC).</param>
/// <param name="ProcessId">Process ID being monitored.</param>
/// <param name="ProcessName">Name of the service running in the process.</param>
/// <param name="CpuPercent">CPU usage percentage (100 per core, so it can exceed 100 on multi-core systems).</param>
/// <param name="MemoryMB">Memory usage in megabytes (working set).</param>
/// <param name="ThreadCount">Number of threads in the process.</param>
public sealed record ProcessMetrics(
    DateTimeOffset Timestamp,
    ProcessId ProcessId,
    string ProcessName,
    double CpuPercent,
    double MemoryMB,
    int ThreadCount);
