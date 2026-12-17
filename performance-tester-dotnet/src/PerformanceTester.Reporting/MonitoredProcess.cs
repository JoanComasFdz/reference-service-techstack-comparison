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
}
