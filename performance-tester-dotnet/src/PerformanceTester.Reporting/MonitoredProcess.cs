using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting;

/// <summary>
/// Information about the monitored service process.
/// </summary>
public sealed record MonitoredProcess
{
    /// <summary>
    /// Process name (e.g., "goReferenceService").
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Process ID (PID).
    /// </summary>
    public required int Pid { get; init; }

    /// <summary>
    /// Port number the service is listening on.
    /// </summary>
    public required int Port { get; init; }

    /// <summary>
    /// The step, in milliseconds, the operating system counted the service's CPU time in (10 on Linux): each phase's CPU
    /// time, the difference of two reads, can be off by up to two steps. Null in a report from before it was recorded.
    /// </summary>
    public double? CpuTimeResolutionMs { get; init; }
}
