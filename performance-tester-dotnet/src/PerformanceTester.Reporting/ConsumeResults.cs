using System.Text.Json.Serialization;

namespace PerformanceTester.Reporting;

/// <summary>
/// Phase 2 consume results.
/// </summary>
public sealed record ConsumeResults
{
    /// <summary>
    /// Consume duration in seconds.
    /// </summary>
    public required double DurationSeconds { get; init; }

    /// <summary>
    /// Average consume throughput (events/second).
    /// </summary>
    public required double ThroughputEventsPerSec { get; init; }

    /// <summary>
    /// The rows the service's database held when the event test ended. It started empty, so a service that stored
    /// every event it answered holds one row per event. Null in a report written before it was recorded.
    /// </summary>
    public int? EventsStored { get; init; }

    /// <summary>
    /// The CPU time the service's process used from the start of the event test to its end, in seconds (all cores
    /// together), read from the operating system at both ends. Null in a report written before it was recorded.
    /// </summary>
    public double? CpuSeconds { get; init; }
}
