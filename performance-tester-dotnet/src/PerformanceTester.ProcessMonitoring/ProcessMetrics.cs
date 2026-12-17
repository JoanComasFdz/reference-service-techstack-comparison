using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.ProcessMonitoring.ValueObjects;

namespace PerformanceTester.ProcessMonitoring;

/// <summary>
/// Resource usage of a process at one point in time.
/// </summary>
/// <param name="Timestamp">When this sample was captured (UTC).</param>
/// <param name="ProcessId">Process ID being monitored.</param>
/// <param name="ProcessName">Name of the service running in the process.</param>
/// <param name="CpuPercent">CPU usage, 100 per fully used core, rounded to two decimals.</param>
/// <param name="MemoryMB">Memory usage (working set), rounded to two decimals.</param>
/// <param name="ThreadCount">Number of threads in the process.</param>
public sealed record ProcessMetrics(
    DateTimeOffset Timestamp,
    ProcessId ProcessId,
    ServiceName ProcessName,
    CpuPercent CpuPercent,
    MemoryMB MemoryMB,
    ThreadCount ThreadCount);
