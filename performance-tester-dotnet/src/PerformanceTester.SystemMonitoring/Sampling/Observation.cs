using Dunet;
using PerformanceTester.SystemMonitoring.Reading;

namespace PerformanceTester.SystemMonitoring.Sampling;

/// <summary>
/// What the shell observed on one step of the sampling loop.
/// </summary>
[Union]
internal partial record Observation
{
    /// <summary>The system was read at <paramref name="At"/>.</summary>
    partial record Read(DateTimeOffset At, CpuReading Cpu, MemoryUsage Memory);

    /// <summary>The system couldn't be read: a file couldn't be read, or a query failed or timed out.</summary>
    partial record Unreadable(string Reason);

    /// <summary>The wait or the read was cancelled: the host is stopping, or a final read ran out of time.</summary>
    partial record Cancelled;
}
