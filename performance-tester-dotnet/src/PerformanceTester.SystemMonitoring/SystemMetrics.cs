using PerformanceTester.Infrastructure.ValueObjects;
using PerformanceTester.SystemMonitoring.ValueObjects;

namespace PerformanceTester.SystemMonitoring;

/// <summary>
/// System-wide resource usage at one point in time.
/// </summary>
/// <remarks>
/// Unlike ProcessMetrics, it covers the whole system, has the memory's total and share in use, and no thread count.
/// </remarks>
/// <param name="Timestamp">When this sample was captured (UTC).</param>
/// <param name="CpuPercent">System-wide CPU usage, from 0 to 100 (100 is every core busy), rounded to two decimals.</param>
/// <param name="MemoryUsed">Memory in use, rounded to two decimals.</param>
/// <param name="MemoryTotal">The system's memory, rounded to two decimals.</param>
/// <param name="MemoryPercent">Memory in use, as a percentage of the total, rounded to two decimals.</param>
public sealed record SystemMetrics(
    DateTimeOffset Timestamp,
    CpuPercent CpuPercent,
    MemoryMB MemoryUsed,
    MemoryMB MemoryTotal,
    MemoryPercent MemoryPercent);
